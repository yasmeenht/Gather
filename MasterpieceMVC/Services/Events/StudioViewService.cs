using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Events;
using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Events;

/// <summary>Reads a studio for one of its two sides. Another organiser, a guest or an admin gets nothing.</summary>
public sealed class StudioViewService(GatherDbContext db, StudioBasket baskets)
{
    private sealed record Access(string Side, int Stamp, int RoomId);

    private async Task<Access?> SideAsync(int requestId, int userId, CancellationToken token)
    {
        if (await Accounts.AccountRoles.IsAdministratorAsync(db, userId, token)) return null;
        var row = await db.PartnerRequests.AsNoTracking().Where(row => row.Id == requestId && row.Studio != null && row.Partner.PartnerType == "events" && row.Room.GatherType == "other")
            .Select(row => new { row.RoomId, row.Partner.OwnerId, row.Studio!.Stamp }).SingleOrDefaultAsync(token);
        if (row is null) return null;
        if (row.OwnerId == userId) return new(EventStudio.Organiser, row.Stamp, row.RoomId);
        return await StudioService.IsCustomerAsync(db, row.RoomId, userId, token) ? new(EventStudio.Customer, row.Stamp, row.RoomId) : null;
    }

    /// <summary>The number that an open page compares. Null when this person may not see the studio.</summary>
    public async Task<int?> StampAsync(int requestId, int userId, CancellationToken token) => (await SideAsync(requestId, userId, token))?.Stamp;

    /// <summary>One number for all studios of an event, for the customer's overview.</summary>
    public async Task<int?> EventStampAsync(int roomId, int userId, CancellationToken token)
    {
        if (!await StudioService.IsCustomerAsync(db, roomId, userId, token)) return null;
        var rows = await db.PartnerRequests.AsNoTracking().Where(row => row.RoomId == roomId)
            .Select(row => new { row.Status, Stamp = row.Studio == null ? 0 : row.Studio.Stamp }).ToListAsync(token);
        // Stamps only grow, and so does the number of answers.
        return rows.Sum(row => row.Stamp * 2 + (row.Status == RequestStatus.New ? 0 : 1));
    }

    public async Task<StudioViewModel?> GetAsync(int requestId, int userId, CancellationToken token)
    {
        if (await SideAsync(requestId, userId, token) is not { } access) return null;
        var request = await db.PartnerRequests.AsNoTracking().Include(row => row.Room).ThenInclude(row => row.City).Include(row => row.Room).ThenInclude(row => row.Occasion)
            .Include(row => row.Partner).Include(row => row.RequestedByUser).Include(row => row.Studio).Include(row => row.Proposals)
            .AsSplitQuery().SingleAsync(row => row.Id == requestId, token);
        var studio = request.Studio!;
        var side = access.Side;
        var closed = StudioService.Closed(request);
        var myTurn = closed is null && studio.Turn == side;
        var allLines = (await db.OfferItems.AsNoTracking().Where(row => row.RequestId == requestId).OrderBy(row => row.Id).ToListAsync(token)).ToLookup(row => row.Version);
        IReadOnlyList<OfferItem> At(int version) => allLines[version].ToList();
        var version = request.OfferVersion ?? 0;
        var current = request.Proposals.SingleOrDefault(row => row.Version == version);
        var sent = At(version);

        var catalogue = await CatalogueAsync(request, token);
        var rules = await db.EventSettings.AsNoTracking().SingleOrDefaultAsync(row => row.PartnerId == request.PartnerId, token);

        // My turn: my unsent basket, or a copy of the last version. The very first basket starts with what is always included.
        IReadOnlyList<OfferItem> lines = sent;
        IReadOnlyList<string> problems = [];
        if (myTurn)
        {
            var basket = StudioBasket.Read(studio.Draft) ?? (version > 0 ? StudioBasket.From(sent)
                : catalogue.Where(item => item.Fixed).Select(item => new BasketLine(item.Kind, item.Id, 1, null))).ToList();
            var priced = await baskets.PriceAsync(request, side, basket, current, sent, DateTime.UtcNow, token);
            (lines, problems) = (priced.Lines, basket.Count == 0 ? [] : priced.Problems);
        }

        // On my turn before I change anything, the marks show what the other side changed. After that they show my own changes. A finished studio has no marks.
        var compareTo = closed is not null ? null : myTurn && studio.Draft is not null ? sent : version > 1 ? At(version - 1) : null;
        var changes = compareTo is null ? [] : StudioBasket.Compare(compareTo, lines);
        var items = catalogue.ToDictionary(item => item.Key);
        var versions = request.Proposals.OrderByDescending(row => row.Version).Select(row => new StudioVersion(row.Version, row.Side, row.Total, row.CreatedAt, row.Note,
            row.OrganiserApprovedAt is not null, row.CustomerApprovedAt is not null, row.ExtraAccepted,
            row.Version > 1 ? StudioBasket.Compare(At(row.Version - 1), At(row.Version)) : [], At(row.Version))).ToList();

        return new StudioViewModel
        {
            RequestId = request.Id, RoomId = request.RoomId, Side = side, RoomName = request.Room.Name, Occasion = request.Room.Occasion?.Name ?? "Event",
            Organiser = request.Partner.Name, Customer = request.RequestedByUser.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "The customer",
            City = request.Room.City?.Name, Area = request.Room.Area, Wishes = request.Note, Date = request.RequestedDate, Time = request.RequestedTime,
            Budget = request.TotalBudget, Guests = request.GroupSize, Status = request.Status, Closed = closed, Turn = studio.Turn, TurnSince = studio.TurnSince,
            Phase = request.Status == RequestStatus.Confirmed ? StudioPhase.Confirmed : !RequestStatus.IsLive(request.Status) ? StudioPhase.Ended
                : studio.Turn == EventStudio.Customer && current?.OrganiserApprovedAt is not null ? StudioPhase.Agreed : StudioPhase.Building,
            EndReason = RequestStatus.IsLive(request.Status) ? null : await db.RequestEvents.Where(row => row.RequestId == requestId && row.ToStatus == request.Status && row.Reason != null)
                .OrderByDescending(row => row.Id).Select(row => row.Reason).FirstOrDefaultAsync(token),
            WasConfirmed = !RequestStatus.IsLive(request.Status) && await db.RequestEvents.AnyAsync(row => row.RequestId == requestId && row.ToStatus == RequestStatus.Confirmed, token),
            CanTakeBack = closed is null && !myTurn && studio.DraftAt is null && (side == EventStudio.Organiser ? current?.OrganiserApprovedAt : current?.CustomerApprovedAt) is not null,
            OtherStarted = studio.Turn != side && studio.DraftAt is not null, Version = version, Stamp = studio.Stamp, DraftAt = myTurn ? studio.DraftAt : null,
            Catalogue = catalogue.Where(item => item.Listed).Select(item => item.Item).ToList(),
            Lines = lines.Select(line => new StudioLine(items.TryGetValue(line.Kind + "-" + line.SourceId, out var found)
                    ? found.Item with { Name = line.Label, Price = line.UnitPrice, Unit = line.Unit }
                    : new StudioItem(line.Kind, line.SourceId, line.Label, null, EventCatalog.Category(line.Kind == EventCatalog.Package ? EventCatalog.Package : "other"), null, line.UnitPrice, line.Unit, null, false),
                line.Quantity, line.Note, line.LineTotal, changes.FirstOrDefault(change => change.Kind == line.Kind && change.SourceId == line.SourceId))).ToList(),
            Removed = changes.Where(change => change.Change == BasketChange.Removed).ToList(), Problems = problems, Total = lines.Sum(line => line.LineTotal),
            Minimum = rules?.MinimumOrder, ValidUntil = current?.ValidUntil, Policy = version > 0 ? current?.CancellationPolicy ?? rules?.CancellationPolicy : rules?.CancellationPolicy,
            LastNote = current?.Note, LastSide = current?.Side, Extra = current?.ExtraAccepted, Versions = versions,
            Messages = await db.RequestMessages.AsNoTracking().Where(row => row.RequestId == requestId && row.OfferVersion == null).OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id).Take(50)
                .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).Select(row => new StudioMessage(row.Side == (side == EventStudio.Customer ? "group" : "partner"), row.Body, row.CreatedAt)).ToListAsync(token)
        };
    }

    private sealed record Entry(StudioItem Item, bool Listed)
    {
        public string Key => Item.Key;
        public string Kind => Item.Kind;
        public int Id => Item.Id;
        public bool Fixed => Item.Fixed && Listed;
    }

    /// <summary>All items, also the hidden ones: an older version may still hold them. Only the listed ones are in the catalogue.</summary>
    private async Task<IReadOnlyList<Entry>> CatalogueAsync(PartnerRequest request, CancellationToken token)
    {
        var free = await baskets.FreeAsync(request.PartnerId, request.RequestedDate, request.Id, token);
        var features = await db.EventFeatures.AsNoTracking().Where(row => row.PartnerId == request.PartnerId).ToListAsync(token);
        var packages = await db.EventPackages.AsNoTracking().Where(row => row.PartnerId == request.PartnerId).OrderBy(row => row.SortOrder).ThenBy(row => row.Title)
            .Select(row => new { row.Id, row.Title, row.Included, row.Price, row.IsHidden, Photo = row.GalleryPhotos.Where(photo => photo.Url != null).OrderBy(photo => photo.SortOrder).Select(photo => photo.Url).FirstOrDefault() })
            .ToListAsync(token);
        var order = EventCatalog.Categories.Select((category, index) => (category.Id, index)).ToDictionary(row => row.Id, row => row.index);
        return packages.Select(row => new Entry(new StudioItem(EventCatalog.Package, row.Id, row.Title, row.Included, EventCatalog.PackageCategory, row.Photo, row.Price, "per_event", null, false), !row.IsHidden))
            .Concat(features.OrderBy(row => order.GetValueOrDefault(row.Category, 99)).ThenBy(row => row.Name)
                .Select(row => new Entry(new StudioItem(EventCatalog.Feature, row.Id, row.Name, row.Description, EventCatalog.Category(row.Category), row.ImageUrl, row.Price, row.Unit,
                    free.TryGetValue(row.Id, out var left) ? Math.Max(0, left) : null, row.AlwaysIncluded), !row.IsHidden))).ToList();
    }
}
