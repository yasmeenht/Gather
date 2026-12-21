using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Matching;

/// <summary>What one room's group wants, plus the numbers the services need around the scorer.</summary>
public sealed record GroupContext(
    int RoomId,
    string GatherType,
    string? Region,
    int GroupSize,
    int TripMinutes,
    GroupFacts Facts,
    IReadOnlyCollection<string> DietNeeds,        // dietary tags any member needs: a place must have all of them
    IReadOnlyList<string> MemberNames);          // for redacting free text before building a provider request

/// <summary>One option that passed every hard filter, with what the pages show about it.</summary>
public sealed record Candidate(
    int? PartnerId,
    int? PlaceId,
    int? SessionId,
    string Title,
    string? Area,
    CandidateFacts Facts,
    string Category,
    string? Description);

/// <summary>The group, every candidate that passed the hard filters, and why there are none when there are none.</summary>
public sealed record CandidateSet(GroupContext Group, IReadOnlyList<Candidate> Candidates, string? EmptyReason);

/// <summary>C09: the same search with the count after each hard filter, for the compromise assistant.
/// Priced = right type, seats and under the budget cap; Dated = also a day everyone is free; Set.Candidates = also diet-safe.</summary>
public sealed record CandidateFunnel(CandidateSet Set, IReadOnlyList<Candidate> Priced, IReadOnlyList<Candidate> Dated);

/// <summary>
/// Builds GroupFacts from submitted preferences and finds the candidates for a room.
/// Removed (can't work): not visible, wrong type, no seats or wrong group size, far over budget (the cap),
/// no day everyone is free while it's open, or missing a member's diet. RuleScorer ranks the rest;
/// being over budget below the cap only costs points.
/// Paying for a subscription only makes a partner visible (PartnerVisibility); it never reaches the score.
/// </summary>
public class CandidateService(GatherDbContext db)
{
    private const int MealMinutes = 120;
    /// <summary>Over budget is scored, not removed, up to this much: 1.5 = 50% over the lowest budget.</summary>
    public const decimal BudgetCap = 1.5m;
    private static readonly string[] SettingQuestions = ["env", "inout"];
    private const string DietQuestion = "diet";

    /// <summary>Null when the room does not exist. Only submitted preferences of joined members count.</summary>
    public async Task<CandidateSet?> FindAsync(int roomId, CancellationToken cancellationToken = default) =>
        (await FunnelAsync(roomId, cancellationToken))?.Set;

    /// <summary>Same filters as FindAsync, keeping what each step removed. Read-only.</summary>
    public async Task<CandidateFunnel?> FunnelAsync(int roomId, CancellationToken cancellationToken = default)
    {
        var group = await GroupAsync(roomId, cancellationToken);
        if (group is null) return null;

        var cap = Money(group.Facts.LowestBudget * BudgetCap);
        var today = PartnerVisibility.AmmanToday();
        var (found, kind, empty) = group.GatherType switch
        {
            "restaurant" => (await RestaurantsAsync(group, today, cancellationToken), "restaurant",
                $"No restaurant costs under {cap} JD per person."),
            "activity" => (await ActivitiesAsync(group, today, cancellationToken), "activity",
                $"No open session fits your dates, your group of {group.GroupSize} and a price under {cap} JD."),
            "tourism" => (await DestinationsAsync(group, cancellationToken), "destination",
                $"No destination {(group.Region is null ? "" : "in your region ")}costs under {cap} JD."),
            _ => (new List<Candidate>(), "", "Event offers come from partners. This opens on Day 7.")
        };
        if (found.Count == 0) return new CandidateFunnel(new CandidateSet(group, [], empty), found, []);

        // No day where everyone is free (and the place is open): it can't happen, so it goes.
        var dated = found.Where(c => c.Facts.Date is not null).ToList();
        if (dated.Count == 0)
            return new CandidateFunnel(new CandidateSet(group, [], $"No day in your dates works for everyone{(kind == "restaurant" ? " while a restaurant is open" : "")}."), found, dated);

        // Diet is a must: the place needs every dietary tag any member chose.
        var safe = dated.Where(c => group.DietNeeds.All(need => c.Facts.Tags.Contains(need, StringComparer.OrdinalIgnoreCase))).ToList();
        if (safe.Count == 0)
            return new CandidateFunnel(new CandidateSet(group, [], $"No {kind} covers everyone's diet: {string.Join(", ", group.DietNeeds)}."), found, dated);

        return new CandidateFunnel(new CandidateSet(group, safe, null), found, dated);
    }

    private async Task<GroupContext?> GroupAsync(int roomId, CancellationToken cancellationToken)
    {
        var room = await db.Rooms
            .AsNoTracking()
            .Where(r => r.Id == roomId)
            .Select(r => new
            {
                r.GatherType, r.StartDate, r.EndDate, r.Region,
                City = r.City != null ? r.City.Name : null,
                Joined = r.RoomMembers.Count(m => m.Status == "joined")
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (room is null) return null;

        var answers = await db.Preferences
            .AsNoTracking()
            .Where(p => p.Member.RoomId == roomId && p.Member.Status == "joined" && p.SubmittedAt != null)
            .OrderBy(p => p.MemberId)
            .Select(p => new
            {
                p.Budget, p.Details, p.Wishes,
                MemberName = p.Member.User == null ? null : p.Member.User.FullName,
                Slots = p.PreferenceSlots.Select(s => new FreeSlot(s.AvailableOn, s.FromHour, s.ToHour)).ToList(),
                Choices = p.PreferenceChoices.Select(c => new
                {
                    c.Option.Question,
                    c.Option.Label,
                    // Interests are tag names; setting tags (Indoor/Outdoor) belong to the setting check instead.
                    Tags = c.Option.OptionTags.Where(t => t.Tag.Kind != "setting").Select(t => t.Tag.Name).ToList()
                }).ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var choices = answers.SelectMany(a => a.Choices).ToList();

        // One entry per member, so the scorer can count who is happy. Diet answers are not interests:
        // they are a must, checked in FindAsync.
        var members = answers.Select(a => new MemberWants(
            a.Budget,
            a.Choices.Where(c => c.Question != DietQuestion).SelectMany(c => c.Tags)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            a.Choices.Where(c => SettingQuestions.Contains(c.Question)).Select(c => c.Label).Distinct().ToList(),
            a.Details, a.Wishes))
            .ToList();

        var facts = new GroupFacts(
            room.StartDate,
            room.EndDate,
            room.GatherType == "tourism" ? null : room.City,
            answers.Count == 0 ? 0 : answers.Min(a => a.Budget),
            answers.Select(a => (IReadOnlyList<FreeSlot>)a.Slots).ToList(),
            members);

        var dietNeeds = choices.Where(c => c.Question == DietQuestion).SelectMany(c => c.Tags)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var memberNames = answers.Select(a => a.MemberName).OfType<string>()
            .SelectMany(name => new[] { name.Trim(), name.Trim().Split(' ')[0] })
            .Where(name => name.Length > 1).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return new GroupContext(roomId, room.GatherType, room.Region, Math.Max(1, room.Joined),
            TripMinutes(choices.Where(c => c.Question == "len").Select(c => c.Label)), facts, dietNeeds, memberNames);
    }

    // ---------- restaurants ----------

    private async Task<List<Candidate>> RestaurantsAsync(GroupContext group, DateOnly today, CancellationToken cancellationToken)
    {
        var budget = group.Facts.LowestBudget * BudgetCap;
        // Filters in SQL: visible partner, restaurant, and the average price of its visible,
        // not sold-out dishes under the cap (over the budget itself only costs points).
        var rows = await PartnerVisibility.PublicDirectory(db.Partners.AsNoTracking(), today)
            .Where(p => p.PartnerType == "restaurant")
            .Where(p => p.MenuItems.Any(m => m.Listing.Moderation == "visible" && !m.IsSoldOut))
            .Where(p => p.MenuItems.Where(m => m.Listing.Moderation == "visible" && !m.IsSoldOut).Average(m => m.Price) <= budget)
            .Select(p => new
            {
                p.Id, p.Name, p.Area, p.Category, p.Description,
                City = p.City.Name,
                Price = p.MenuItems.Where(m => m.Listing.Moderation == "visible" && !m.IsSoldOut).Average(m => m.Price),
                Hours = p.PartnerHours.Select(h => new OpeningHours(h.Weekday, h.IsClosed, h.OpensAt, h.ClosesAt)).ToList(),
                Tags = p.PartnerTags.Select(t => t.Tag.Name).ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        return rows.Select(p =>
        {
            var (date, start) = CommonSlot(group.Facts, MealMinutes, (day, start) => IsOpen(p.Hours, day, start, MealMinutes));
            var facts = new CandidateFacts(p.City, Math.Round(p.Price, 2), date, start, MealMinutes,
                p.Tags.Contains("Outdoor", StringComparer.OrdinalIgnoreCase), p.Tags);
            return new Candidate(p.Id, null, null, p.Name, p.Area, facts, p.Category ?? "Restaurant", p.Description);
        }).ToList();
    }

    // ---------- activities ----------

    private async Task<List<Candidate>> ActivitiesAsync(GroupContext group, DateOnly today, CancellationToken cancellationToken)
    {
        var (budget, size) = (group.Facts.LowestBudget * BudgetCap, (short)group.GroupSize);
        var (start, end) = (group.Facts.StartDate, group.Facts.EndDate);

        // Filters in SQL: visible activity partner -> visible listing -> active activity under the price cap and
        // group size -> open session inside the room's dates with enough free seats.
        var partners = PartnerVisibility.PublicDirectory(db.Partners.AsNoTracking(), today);
        var available = from session in db.ActivitySessions
                        join partner in partners on session.Activity.Listing.PartnerId equals partner.Id
                        let activity = session.Activity
                        where partner.PartnerType == "activity" && activity.Listing.Kind == "activity"
                            && activity.Listing.Moderation == "visible" && activity.Status == "active"
                            && activity.Price <= budget && activity.MinGroup <= size && activity.MaxGroup >= size
                            && session.Status == "open" && session.SessionDate >= start && session.SessionDate <= end
                            && session.SessionDate >= today && session.Capacity - session.SeatsBooked >= size
                        select new
                        {
                            PartnerId = partner.Id, PartnerName = partner.Name, partner.Area, City = partner.City.Name,
                            activity.ListingId, activity.Name, activity.Category, activity.Description, activity.Price,
                            activity.DurationMinutes, SessionId = session.Id, session.SessionDate, session.StartTime
                        };
        var sessions = await available.ToListAsync(cancellationToken);
        if (sessions.Count == 0) return [];

        // Tags in one more query for all those partners and listings (no query per session).
        var partnerIds = sessions.Select(s => s.PartnerId).Distinct().ToList();
        var listingIds = sessions.Select(s => s.ListingId).Distinct().ToList();
        var partnerTags = (await db.PartnerTags.AsNoTracking()
                .Where(t => partnerIds.Contains(t.PartnerId)).Select(t => new { t.PartnerId, t.Tag.Name })
                .ToListAsync(cancellationToken))
            .ToLookup(t => t.PartnerId, t => t.Name);
        var listingTags = (await db.ListingTags.AsNoTracking()
                .Where(t => listingIds.Contains(t.ListingId)).Select(t => new { t.ListingId, t.Tag.Name })
                .ToListAsync(cancellationToken))
            .ToLookup(t => t.ListingId, t => t.Name);

        var options = sessions
            .Select(s =>
            {
                var tags = partnerTags[s.PartnerId].Concat(listingTags[s.ListingId]).Append(s.Category)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var facts = new CandidateFacts(s.City, s.Price, s.SessionDate, s.StartTime, s.DurationMinutes,
                    tags.Contains("Outdoor", StringComparer.OrdinalIgnoreCase), tags);
                return (s.ListingId,
                    Candidate: new Candidate(s.PartnerId, null, s.SessionId, s.Name, s.Area, facts, s.Category, s.Description));
            });
        return BestActivitySessions(group.Facts, group.GroupSize, options);
    }

    public static List<Candidate> BestActivitySessions(GroupFacts group, int joinedCount,
        IEnumerable<(int ListingId, Candidate Candidate)> options)
    {
        // A missing submission cannot count as availability.
        if (group.MemberSlots.Count != joinedCount) return [];

        return options
            .Where(x => x.Candidate.Facts.Date is DateOnly day &&
                RuleScorer.IsOnSharedFreeDay(day, group.MemberSlots))
            .GroupBy(x => x.ListingId)
            .Select(g => g
                .OrderByDescending(x => RuleScorer.Score(group, x.Candidate.Facts).Score)
                .ThenBy(x => x.Candidate.Facts.Date).ThenBy(x => x.Candidate.Facts.Start)
                .First().Candidate)
            .ToList();
    }

    // ---------- tourism ----------

    private async Task<List<Candidate>> DestinationsAsync(GroupContext group, CancellationToken cancellationToken)
    {
        var (budget, region) = (group.Facts.LowestBudget * BudgetCap, group.Region);
        var rows = await db.Places
            .AsNoTracking()
            .Where(p => p.Kind == "destination" && p.Status == "live")
            .Where(p => region == null || (p.City != null && p.City.Region == region))
            .Where(p => (p.PriceFrom ?? 0) <= budget)
            .Select(p => new
            {
                p.Id, p.Name, p.Area, p.Category, p.Description,
                City = p.City != null ? p.City.Name : "",
                Price = p.PriceFrom ?? 0,
                Tags = p.PlaceTags.Select(t => t.Tag.Name).ToList()
            })
            .ToListAsync(cancellationToken);

        var (date, start) = CommonSlot(group.Facts, group.TripMinutes, (_, _) => true);
        return rows.Select(p =>
        {
            var facts = new CandidateFacts(p.City, p.Price, date, start, group.TripMinutes,
                p.Tags.Contains("Outdoor", StringComparer.OrdinalIgnoreCase) || p.Tags.Contains("Nature", StringComparer.OrdinalIgnoreCase),
                p.Tags);
            return new Candidate(null, p.Id, null, p.Name, p.Area, facts, p.Category, p.Description);
        }).ToList();
    }

    // ---------- shared helpers ----------

    private sealed record OpeningHours(byte Weekday, bool IsClosed, TimeOnly? OpensAt, TimeOnly? ClosesAt);

    /// <summary>
    /// The earliest day in the room's window where every member has a slot (and the place is open),
    /// starting at the latest common from_hour. A day where the whole visit also fits everyone wins over one
    /// where it only starts in time. (null, null) when no such day exists; the scorer then fails dates and hours.
    /// </summary>
    private static (DateOnly? Date, TimeOnly? Start) CommonSlot(GroupFacts facts, int minutes, Func<DateOnly, TimeOnly, bool> open)
    {
        if (facts.MemberSlots.Count == 0) return (null, null);
        (DateOnly, TimeOnly)? fallback = null;

        for (var day = facts.StartDate; day <= facts.EndDate; day = day.AddDays(1))
        {
            var slots = facts.MemberSlots
                .Select(member => member.Where(s => s.Date == day).OrderBy(s => s.FromHour).FirstOrDefault())
                .ToList();
            if (slots.Any(s => s is null)) continue;

            var startHour = slots.Max(s => s!.FromHour);
            var endHour = slots.Min(s => s!.ToHour);
            if (startHour >= 24) continue;
            var start = new TimeOnly(startHour, 0);
            if (!open(day, start)) continue;

            if (startHour * 60 + minutes <= endHour * 60) return (day, start);
            fallback ??= (day, start);
        }
        return fallback is { } f ? (f.Item1, f.Item2) : (null, null);
    }

    /// <summary>
    /// partner_hours for that weekday (0 = Sunday, like DayOfWeek): not closed, open by the start, and still open at the end.
    /// No row means the hours are unknown: open. Closing at or before opening means after midnight.
    /// </summary>
    private static bool IsOpen(IReadOnlyList<OpeningHours> hours, DateOnly day, TimeOnly start, int minutes)
    {
        var today = hours.FirstOrDefault(h => h.Weekday == (byte)day.DayOfWeek);
        if (today is null) return true;
        if (today.IsClosed) return false;
        if (today.OpensAt is { } opens && start < opens) return false;
        if (today.ClosesAt is { } closes && closes > (today.OpensAt ?? TimeOnly.MinValue))
            return start.ToTimeSpan().TotalMinutes + minutes <= closes.ToTimeSpan().TotalMinutes;
        return true;
    }

    /// <summary>The "len" answer: the most chosen length, the shorter one on a tie. Half day 240, Full day / Weekend 480.</summary>
    private static int TripMinutes(IEnumerable<string> lengths)
    {
        static int Minutes(string label) => label == "Half day" ? 240 : 480;
        var chosen = lengths.GroupBy(l => l)
            .OrderByDescending(g => g.Count()).ThenBy(g => Minutes(g.Key))
            .Select(g => g.Key).FirstOrDefault();
        return chosen is null ? 480 : Minutes(chosen);
    }

    private static string Money(decimal value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
