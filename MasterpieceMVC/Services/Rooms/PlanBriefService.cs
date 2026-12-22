using System.Globalization;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Email;
using MasterpieceMVC.Services.Matching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>The facts of a locked plan. Built only by C#; the AI never supplies a number.</summary>
public sealed record PlanFacts(int RoomId, string RoomName, string Place, string? Area, DateOnly Date, TimeOnly? Time,
    int? DurationMinutes, decimal? PricePerPerson, IReadOnlyList<(string Diet, int People)> Diets, string MapLink, string PlanLink,
    decimal? Total = null);

/// <summary>GET /api/ai/rooms/{id}/plan-brief. Source is "ai" or "template".</summary>
public sealed record PlanBriefDto(IReadOnlyList<string> Lines, string Share, string Source);

/// <summary>C10: the final-plan brief, the WhatsApp share text and the calendar file.</summary>
public sealed partial class PlanBriefService(GatherDbContext db, RoomQueryService rooms, AiTextClient ai, PublicLinks links, IMemoryCache cache)
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private const int ShareLimit = 600;
    // Batch 10: the brief lines are pure facts, so they always come from the template. The AI only words the
    // group-chat message, with placeholders for every fact and only PlainWording's words around them (a live test
    // showed it inventing "activities all day" and "we'll cover the cost"). The price stays in the lines only.
    private static readonly string[] SharePlaceholders = ["{place}", "{area}", "{date}", "{time}", "{map}"];

    private static readonly string Instructions = $$"""
        Write one short, friendly message for a group chat announcing a plan. Return only a JSON object:
        {"share":"..."}
        At most 300 characters. Use these placeholders instead of facts: {place}, {area}, {date}, {time}, {map}.
        Use only the placeholders listed in "available". It must contain {place} and {date}.
        Never write digits, prices, links, names, food, activities, weather or times of day yourself.
        Apart from the placeholders, use only these words: {{PlainWording.ForPrompt}}.
        """;

    /// <summary>The locked plan facts, or null when I'm not a joined member or nothing is locked.</summary>
    public async Task<PlanFacts?> FactsAsync(int roomId, int userId, CancellationToken token = default)
    {
        var access = await rooms.FindForMemberAsync(roomId, userId);
        if (access is null || access.MyStatus != "joined" || access.Stage is not ("final" or "done")) return null;

        var plan = await db.Recommendations.AsNoTracking()
            .Where(r => r.RoomId == roomId && r.Room.GatherType != "other" && r.IsFinal && r.PlannedDate != null)
            .Select(r => new
            {
                r.PlaceId, FreePriceLabel = r.Place != null ? r.Place.PriceLabel : null,
                RoomName = r.Room.Name, r.Title, r.Area, r.RuleScores, r.Room.GatherType, r.PlannedDate, r.PlannedTime, r.EstimatedSpend,
                City = r.Partner != null ? r.Partner.City.Name : r.Place != null && r.Place.City != null ? r.Place.City.Name : null,
                Duration = r.Session != null ? r.Session.Activity.DurationMinutes : (short?)null,
                Joined = r.Room.RoomMembers.Count(m => m.Status == "joined")
            })
            .FirstOrDefaultAsync(token);
        if (plan is null) return await EventFactsAsync(roomId, token);

        // Diet needs as counts of people per tag, never who.
        var diets = await db.PreferenceChoices.AsNoTracking()
            .Where(c => c.Preference.Member.RoomId == roomId && c.Preference.Member.Status == "joined" &&
                c.Preference.SubmittedAt != null && c.Option.Question == "diet")
            .Select(c => new { c.Preference.MemberId, Tags = c.Option.OptionTags.Select(t => t.Tag.Name).ToList() })
            .ToListAsync(token);
        var dietCounts = diets.SelectMany(d => d.Tags.Select(tag => (Tag: tag, d.MemberId))).Distinct()
            .GroupBy(d => d.Tag).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())).ToList();

        var area = string.IsNullOrWhiteSpace(plan.Area) ? plan.City : plan.Area;
        var perPerson = Matching.RecommendationService.SavedPrice(plan.RuleScores) ??
            (plan.EstimatedSpend is { } spend ? Math.Round(spend / Math.Max(1, plan.Joined), 2) : (decimal?)null);
        if (perPerson == 0 && plan.PlaceId is not null && RecommendationService.SavedFree(plan.RuleScores) != true &&
            !CataloguePrice.IsExplicitlyFree(plan.FreePriceLabel)) perPerson = null;
        var map = "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(plan.Title + (area is null ? "" : " " + area));
        return new PlanFacts(roomId, plan.RoomName, plan.Title, area, plan.PlannedDate!.Value, plan.PlannedTime,
            Matching.RecommendationService.SavedDuration(plan.RuleScores) ?? plan.Duration ??
                (plan.GatherType == "restaurant" ? 120 : null), perPerson, dietCounts, map, new Uri(links.Origin, $"/pages/final/final.html?room={roomId}").AbsoluteUri);
    }

    /// <summary>
    /// An event room is locked by accepting an organiser's offer, not by a recommendation. Its facts are the accepted
    /// offer's: the organiser, the offer date and the offer total. No time or per-person price is invented.
    /// (Accepting turns the brief into a confirmed reservation, so the intent is not "brief" any more.)
    /// </summary>
    private async Task<PlanFacts?> EventFactsAsync(int roomId, CancellationToken token)
    {
        var offers = await db.PartnerRequests.AsNoTracking()
            .Where(r => r.RoomId == roomId && r.Room.GatherType == "other" &&
                r.Intent == "reservation" && r.Status == "confirmed" && r.OfferVersion != null && r.OfferTotal != null && r.OfferDate != null)
            .Select(r => new { RoomName = r.Room.Name, r.Partner.Name, r.Partner.Area, r.Partner.CityId, r.OfferDate, r.OfferTotal })
            .Take(2).ToListAsync(token);
        if (offers.Count != 1) return null;
        var offer = offers[0];
        var area = string.IsNullOrWhiteSpace(offer.Area)
            ? await db.Cities.Where(c => c.Id == offer.CityId).Select(c => c.Name).FirstOrDefaultAsync(token)
            : offer.Area;
        var map = "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(offer.Name + (area is null ? "" : " " + area));
        return new PlanFacts(roomId, offer.RoomName, offer.Name, area, offer.OfferDate!.Value, null, null, null, [], map,
            new Uri(links.Origin, $"/pages/final/final.html?room={roomId}").AbsoluteUri, offer.OfferTotal);
    }

    /// <summary>The brief. Cached per room for 30 minutes so reloading does not call the AI again.</summary>
    public async Task<PlanBriefDto?> BriefAsync(int roomId, int userId, CancellationToken token = default)
    {
        var facts = await FactsAsync(roomId, userId, token);
        if (facts is null) return null;
        // Cache only identical rendered facts. A corrected area or offer must not reuse the previous text.
        var template = Template(facts);
        var fingerprint = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { template.Lines, facts.PlanLink }));
        var key = ("Gather.PlanBrief", roomId, Convert.ToHexString(fingerprint));
        if (cache.TryGetValue<PlanBriefDto>(key, out var cached) && cached is not null) return cached;

        var brief = await AiBriefAsync(facts, token) ?? template;
        return cache.Set(key, brief, TimeSpan.FromMinutes(30));
    }

    public static PlanBriefDto Template(PlanFacts facts)
    {
        var values = Values(facts);
        var lines = new List<string> { values["{place}"] + (facts.Area is null ? "" : " · " + values["{area}"]) };
        lines.Add(facts.Time is null ? values["{date}"] : $"{values["{date}"]} at {values["{time}"]}");
        if (facts.Total is null) lines.Add(CataloguePrice.PerPerson(facts.PricePerPerson, "About "));
        if (facts.Total is { } total) lines.Add($"Accepted offer: {Money(total)} JD total");
        if (facts.Diets.Count > 0)
            lines.Add("Diet notes: " + string.Join(", ", facts.Diets.Select(d => $"{d.Diet} ({People(d.People)})")));
        lines.Add("Map: " + facts.MapLink);

        var share = new StringBuilder($"Our plan is set! {values["{place}"]}");
        if (facts.Area is not null) share.Append(", ").Append(values["{area}"]);
        share.Append(" · ").Append(values["{date}"]);
        if (facts.Time is not null) share.Append(" at ").Append(values["{time}"]);
        if (facts.Total is null) share.Append(" · ").Append(CataloguePrice.PerPerson(facts.PricePerPerson, "About "));
        if (facts.Total is { } offerTotal) share.Append(" · ").Append(Money(offerTotal)).Append(" JD total");
        var details = " · Details: " + facts.PlanLink;
        var map = ". Map: " + facts.MapLink;
        // Percent-encoded map URLs can be very long. Omit the optional map rather than slicing a URL.
        if (share.Length + map.Length + details.Length <= ShareLimit) share.Append(map);
        var message = share.Length + details.Length <= ShareLimit ? share + details : facts.PlanLink;
        return new PlanBriefDto(lines, message, "template");
    }

    private async Task<PlanBriefDto?> AiBriefAsync(PlanFacts facts, CancellationToken token)
    {
        var values = Values(facts);
        var available = SharePlaceholders.Where(values.ContainsKey).ToArray();
        // Only which facts exist leaves the server, never the facts or any name.
        var prompt = JsonSerializer.Serialize(new { available, dietNotes = facts.Diets.Count > 0 });
        return await ai.AskAsync(Instructions, prompt, reply => Accept(reply, facts), token, AiFeature.PlanBrief);
    }

    /// <summary>
    /// Checks an AI share message and fills in the C# facts. Null when any rule is broken. The lines are always
    /// the template's; "ai" means only the share message was worded by the model.
    /// </summary>
    public static PlanBriefDto? Accept(string reply, PlanFacts facts)
    {
        var values = Values(facts);
        using var document = JsonDocument.Parse(reply);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("share", out var shareJson) || shareJson.ValueKind != JsonValueKind.String)
            return null;
        var share = shareJson.GetString()!.Trim();
        if (share.Length is 0 or > 300 || !share.Contains("{place}") || !share.Contains("{date}")) return null;
        if (Digit().IsMatch(share)) return null;                                     // numbers only come from C#
        var withoutPlaceholders = Placeholder().Replace(share, "");
        if (withoutPlaceholders.Contains('{') || withoutPlaceholders.Contains('}')) return null;
        if (Placeholder().Matches(share).Any(m => !values.ContainsKey(m.Value) || !SharePlaceholders.Contains(m.Value))) return null;
        if (AiResponseValidator.HasPrivateDetails(withoutPlaceholders) || !PlainWording.UsesOnlyPlainWords(share)) return null;
        var filled = Placeholder().Replace(share, m => values[m.Value]);
        filled = char.ToUpperInvariant(filled[0]) + filled[1..];      // "hey friends!" → "Hey friends!"
        if (facts.Total is decimal total) filled += $" · {Money(total)} JD total";
        var message = filled + " · Details: " + facts.PlanLink;
        return message.Length <= ShareLimit ? new PlanBriefDto(Template(facts).Lines, message, "ai") : null;
    }

    /// <summary>An iCalendar file for the locked plan, in Amman local time.</summary>
    public static string Calendar(PlanFacts facts, DateTime nowUtc)
    {
        var text = new StringBuilder();
        void Line(string value) => text.Append(Fold(value)).Append("\r\n");
        Line("BEGIN:VCALENDAR");
        Line("VERSION:2.0");
        Line("PRODID:-//Gather//Final plan//EN");
        Line("CALSCALE:GREGORIAN");
        Line("BEGIN:VEVENT");
        Line($"UID:gather-room-{facts.RoomId}@gather");
        Line("DTSTAMP:" + nowUtc.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture));
        if (facts.Time is { } time)
        {
            var start = facts.Date.ToDateTime(time);
            Line("DTSTART;TZID=Asia/Amman:" + start.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture));
            if (facts.DurationMinutes is > 0)
                Line("DTEND;TZID=Asia/Amman:" + start.AddMinutes(facts.DurationMinutes.Value).ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture));
        }
        else
        {
            Line("DTSTART;VALUE=DATE:" + facts.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            Line("DTEND;VALUE=DATE:" + facts.Date.AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        }
        Line("SUMMARY:" + Escape($"{facts.RoomName}: {facts.Place}"));
        Line("LOCATION:" + Escape(facts.Place + (facts.Area is null ? "" : ", " + facts.Area)));
        Line("URL:" + facts.PlanLink);
        Line("DESCRIPTION:" + Escape("Map: " + facts.MapLink));
        Line("END:VEVENT");
        Line("END:VCALENDAR");
        return text.ToString();
    }

    private static Dictionary<string, string> Values(PlanFacts facts)
    {
        var values = new Dictionary<string, string>
        {
            ["{place}"] = facts.Place,
            ["{date}"] = facts.Date.ToString("dddd, MMMM d", En),
            ["{map}"] = facts.MapLink
        };
        if (facts.Area is not null) values["{area}"] = facts.Area;
        if (facts.Time is { } time) values["{time}"] = time.ToString("h:mm tt", En);
        if (facts.PricePerPerson is { } price) values["{price}"] = price.ToString("0.##", CultureInfo.InvariantCulture) + " JD";
        return values;
    }

    private static string Money(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string People(int n) => n == 1 ? "1 person" : $"{n} people";

    // RFC 5545: escape backslash, semicolon, comma and newlines; fold lines longer than 75 octets.
    private static string Escape(string value) =>
        value.ReplaceLineEndings("\n").Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\n", "\\n");

    private static string Fold(string line)
    {
        if (Encoding.UTF8.GetByteCount(line) <= 75) return line;
        var result = new StringBuilder();
        var count = 0;
        foreach (var rune in line.EnumerateRunes())     // never split an emoji or other multi-byte letter
        {
            var size = rune.Utf8SequenceLength;
            if (count + size > 74) { result.Append("\r\n "); count = 1; }
            result.Append(rune.ToString());
            count += size;
        }
        return result.ToString();
    }

    [GeneratedRegex(@"\{[a-z]+\}")] private static partial Regex Placeholder();
    [GeneratedRegex(@"\d")] private static partial Regex Digit();
}
