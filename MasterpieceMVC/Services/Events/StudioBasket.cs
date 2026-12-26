using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Events;

/// <summary>One line as the page sends it. It holds no price: prices come from the catalogue or from the last version.</summary>
public sealed record BasketLine(string Kind, int Id, int Quantity, string? Note);

/// <summary>A basket with real prices, and everything that stops it from being sent.</summary>
public sealed record PricedBasket(IReadOnlyList<OfferItem> Lines, decimal Total, IReadOnlyList<string> Problems);

public enum BasketChange { Added, Removed, More, Fewer, Price, Note }
public sealed record BasketDifference(string Kind, int SourceId, string Label, BasketChange Change, string Text);

/// <summary>Reads, prices and compares baskets. The browser only names items and quantities.</summary>
public sealed class StudioBasket(GatherDbContext db)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Null when the text is not a basket.</summary>
    public static IReadOnlyList<BasketLine>? Read(string? json)
    {
        if (json is null or { Length: > 40_000 }) return null;
        try
        {
            var lines = JsonSerializer.Deserialize<List<BasketLine?>>(json, Json);
            if (lines is null || lines.Count > EventCatalog.MaxLines || lines.Any(line => line is not { Kind: EventCatalog.Package or EventCatalog.Feature, Id: > 0, Quantity: > 0, Note: null or { Length: <= 200 } }) ||
                lines.DistinctBy(line => (line!.Kind, line.Id)).Count() != lines.Count) return null;
            return lines.Select(line => line! with { Note = string.IsNullOrWhiteSpace(line!.Note) ? null : line.Note.Trim() }).ToList();
        }
        catch (JsonException) { return null; }
    }

    public static string Write(IEnumerable<BasketLine> lines) => JsonSerializer.Serialize(lines, Json);

    public static IEnumerable<BasketLine> From(IEnumerable<OfferItem> lines) => lines.Select(line => new BasketLine(line.Kind, line.SourceId, line.Quantity, line.Note));

    public static bool PricesHold(EventProposal? current, DateTime now) => current is not null && (current.ValidUntil is null || current.ValidUntil > now);

    /// <summary>
    /// The organiser always sends today's catalogue prices. The customer keeps the prices of the last version until it runs out,
    /// and pays the catalogue price for what they add.
    /// </summary>
    public async Task<PricedBasket> PriceAsync(PartnerRequest request, string side, IReadOnlyList<BasketLine> basket, EventProposal? current,
        IReadOnlyList<OfferItem> before, DateTime now, CancellationToken token)
    {
        var guests = (int)request.GroupSize;
        var features = await db.EventFeatures.AsNoTracking().Where(row => row.PartnerId == request.PartnerId).ToDictionaryAsync(row => row.Id, token);
        var packages = await db.EventPackages.AsNoTracking().Where(row => row.PartnerId == request.PartnerId).ToDictionaryAsync(row => row.Id, token);
        var free = await FreeAsync(request.PartnerId, request.RequestedDate, request.Id, token);
        var old = before.ToDictionary(line => (line.Kind, line.SourceId));
        var keeps = side == EventStudio.Customer && PricesHold(current, now);
        var lines = new List<OfferItem>();
        var problems = new List<string>();

        foreach (var item in basket)
        {
            var earlier = old.GetValueOrDefault((item.Kind, item.Id));
            var feature = item.Kind == EventCatalog.Feature ? features.GetValueOrDefault(item.Id) : null;
            var package = item.Kind == EventCatalog.Package ? packages.GetValueOrDefault(item.Id) : null;
            if (feature is null && package is null) { problems.Add("One item is not in this catalogue. Take it out."); continue; }

            var kept = keeps ? earlier : null;
            var label = kept?.Label ?? feature?.Name ?? package!.Title;
            var unit = kept?.Unit ?? feature?.Unit ?? "per_event";
            var price = kept?.UnitPrice ?? feature?.Price ?? package!.Price;
            if (earlier is null && (feature?.IsHidden ?? package!.IsHidden)) problems.Add($"{label} is no longer offered. Take it out.");
            if (item.Quantity > EventCatalog.Limit(unit) && item.Quantity != earlier?.Quantity)
                problems.Add(unit == "per_event" ? $"{label} has one fixed price, so it is counted once." : $"Use at most {EventCatalog.Limit(unit)} for {label}.");
            if (feature is not null && free.TryGetValue(feature.Id, out var left) && EventCatalog.Pieces(unit, item.Quantity, guests) > left)
                problems.Add(left <= 0 ? $"{label} is taken on this day." : $"Only {left} of {label} are free on this day.");
            lines.Add(new OfferItem
            {
                RequestId = request.Id, Kind = item.Kind, SourceId = item.Id, Label = label, UnitPrice = price, Unit = unit,
                Quantity = (short)Math.Min(item.Quantity, short.MaxValue), Note = item.Note, LineTotal = EventCatalog.LineTotal(unit, price, item.Quantity, guests)
            });
        }

        // Delivery and other fixed parts stay. The organiser may leave them out as a favour, and then they stay out.
        if (side == EventStudio.Customer)
            foreach (var fixedPart in features.Values.Where(row => row.AlwaysIncluded && old.ContainsKey((EventCatalog.Feature, row.Id)) && lines.All(line => line.Kind != EventCatalog.Feature || line.SourceId != row.Id)))
                problems.Add($"{fixedPart.Name} is always included. Only the organiser can leave it out.");

        var total = lines.Sum(line => line.LineTotal);
        if (lines.Count == 0) problems.Add("The basket is empty.");
        else if (total > EventCatalog.MaxTotal) problems.Add("The total is too high.");
        return new(lines, total, problems);
    }

    /// <summary>
    /// What is left of each limited item on one day. Only confirmed events take stock: counting open proposals
    /// would let one customer block a date without booking it.
    /// </summary>
    public async Task<Dictionary<int, int>> FreeAsync(int partnerId, DateOnly day, int exceptRequestId, CancellationToken token)
    {
        var free = await db.EventFeatures.AsNoTracking().Where(row => row.PartnerId == partnerId && row.Available != null)
            .ToDictionaryAsync(row => row.Id, row => row.Available!.Value, token);
        if (free.Count == 0) return free;
        var taken = await db.OfferItems.AsNoTracking().Where(row => row.Kind == EventCatalog.Feature && row.Request.PartnerId == partnerId &&
                row.RequestId != exceptRequestId && row.Request.RequestedDate == day && row.Request.Status == RequestStatus.Confirmed && row.Version == row.Request.OfferVersion)
            .Select(row => new { row.SourceId, row.Unit, row.Quantity, row.Request.GroupSize }).ToListAsync(token);
        foreach (var line in taken)
            if (free.ContainsKey(line.SourceId)) free[line.SourceId] -= EventCatalog.Pieces(line.Unit, line.Quantity, line.GroupSize);
        return free;
    }

    /// <summary>Why the organiser cannot take one more event on this day. Null when they can.</summary>
    public async Task<string?> DayProblemAsync(int partnerId, DateOnly day, int exceptRequestId, CancellationToken token)
    {
        if (await db.PartnerClosedDays.AnyAsync(row => row.PartnerId == partnerId && row.ClosedOn == day, token)) return "The organiser is closed on this day.";
        var limit = await db.EventSettings.Where(row => row.PartnerId == partnerId).Select(row => (byte?)row.EventsPerDay).SingleOrDefaultAsync(token) ?? 1;
        var booked = await db.PartnerRequests.CountAsync(row => row.PartnerId == partnerId && row.Id != exceptRequestId &&
            row.RequestedDate == day && row.Status == RequestStatus.Confirmed, token);
        return booked >= limit ? "The organiser is fully booked on this day." : null;
    }

    public static IReadOnlyList<BasketDifference> Compare(IReadOnlyList<OfferItem> before, IReadOnlyList<OfferItem> after)
    {
        var old = before.ToDictionary(line => (line.Kind, line.SourceId));
        var result = new List<BasketDifference>();
        foreach (var line in after)
        {
            BasketDifference Changed(BasketChange change, string text) => new(line.Kind, line.SourceId, line.Label, change, text);
            if (!old.Remove((line.Kind, line.SourceId), out var was)) { result.Add(Changed(BasketChange.Added, "New")); continue; }
            if (line.Quantity > was.Quantity) result.Add(Changed(BasketChange.More, $"{was.Quantity} to {line.Quantity}"));
            else if (line.Quantity < was.Quantity) result.Add(Changed(BasketChange.Fewer, $"{was.Quantity} to {line.Quantity}"));
            if (line.UnitPrice != was.UnitPrice || line.Unit != was.Unit) result.Add(Changed(BasketChange.Price, $"{was.UnitPrice:0.##} to {line.UnitPrice:0.##} JD"));
            if (line.Note != was.Note) result.Add(Changed(BasketChange.Note, "New note"));
        }
        result.AddRange(old.Values.Select(line => new BasketDifference(line.Kind, line.SourceId, line.Label, BasketChange.Removed, "Taken out")));
        return result;
    }
}
