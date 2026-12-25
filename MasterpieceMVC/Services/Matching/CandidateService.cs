using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Tours;
using MasterpieceMVC.Helpers;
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
    bool NeedsStepFree = false,                   // someone needs step-free access: stairs are out, "not stated" stays
    byte? YoungestAge = null,                     // activities for older people are out
    bool Guided = false);                         // a trip that looks for guided tours, not for places alone

/// <summary>One option that passed every hard filter, with what the pages show about it.</summary>
public sealed record Candidate(
    int? PartnerId,
    int? PlaceId,
    int? SessionId,
    string Title,
    string? Area,
    CandidateFacts Facts,
    string Category,
    string? Description, double? StraightLineKm = null, int? TourId = null, int? DepartureId = null);

/// <summary>The group, every candidate that passed the hard filters, and why there are none when there are none.</summary>
public sealed record CandidateSet(GroupContext Group, IReadOnlyList<Candidate> Candidates, string? EmptyReason);

/// <summary>C09: the same search with the count after each hard filter, for the compromise assistant.
/// Priced = right type, seats and under the budget cap; Dated = also a day everyone is free; Set.Candidates = also diet-safe.</summary>
public sealed record CandidateFunnel(CandidateSet Set, IReadOnlyList<Candidate> Priced, IReadOnlyList<Candidate> Dated);

/// <summary>
/// Builds GroupFacts from submitted preferences and finds the candidates for a room.
/// Removed (can't work): not visible, wrong type, no seats or wrong group size, over the lowest submitted maximum,
/// no day everyone is free while it's open, or missing a member's diet. RuleScorer ranks the rest.
/// Paying for a subscription only makes a partner visible (PartnerVisibility); it never reaches the score.
/// </summary>
public class CandidateService(GatherDbContext db)
{
    private static readonly string[] SettingQuestions = ["env", "inout"];
    private const string DietQuestion = "diet";
    private static readonly string[] AnythingAnswers = ["Anything", "Open to anything"];     // together with a food, it means any food

    /// <summary>Null when the room does not exist. Only submitted preferences of joined members count.</summary>
    public async Task<CandidateSet?> FindAsync(int roomId, CancellationToken cancellationToken = default) =>
        (await FunnelAsync(roomId, cancellationToken))?.Set;

    /// <summary>Same filters as FindAsync, keeping what each step removed. Read-only.</summary>
    public async Task<CandidateFunnel?> FunnelAsync(int roomId, CancellationToken cancellationToken = default, int? specificSession = null, int? specificDeparture = null)
    {
        var group = await GroupAsync(roomId, cancellationToken);
        if (group is null) return null;

        if (group.Facts.MemberSlots.Count != group.GroupSize)
            return new CandidateFunnel(new CandidateSet(group, [], "Waiting for submitted availability."), [], []);

        var today = PartnerVisibility.AmmanToday();
        var (tours, noTour) = group.Guided ? await TourMatcher.FindAsync(db, group, today, cancellationToken, specificDeparture) : ([], null);
        var (found, kind, empty) = group.GatherType switch
        {
            "tourism" when group.Guided => (tours, "tour", noTour ?? ""),
            "restaurant" => (await RestaurantsAsync(group, today, cancellationToken), "restaurant",
                $"No restaurant fits the group and everyone’s price limit."),
            "activity" => (await ActivitiesAsync(group, today, cancellationToken, specificSession), "activity",
                $"No open session fits your dates, your group of {group.GroupSize}{(group.YoungestAge is null ? "" : $", the youngest age ({group.YoungestAge})")} and everyone’s price limit."),
            "tourism" => (await DestinationsAsync(group, cancellationToken), "destination",
                $"No destination {(group.Region is null ? "" : "in your region ")}has a known price within everyone’s limit."),
            _ => (new List<Candidate>(), "", RecommendationService.EventMessage)
        };
        // A restaurant or activity room set in a city only gets places in that city.
        // The city check stays in the score, but a place in another city is never offered. Trips use the region.
        if (found.Count > 0)
        {
            found = KeepRoomCity(group.Facts.City, kind, found);
            if (found.Count == 0) empty = $"No {kind} in {group.Facts.City!.Trim()} fits your group yet. Places in other cities are not suggested.";
        }
        if (found.Count > 0)
        {
            found = WithinSelectedRadii(found, group.Facts.Members);
            if (found.Count == 0) empty = "No option meets the group’s requirements.";
        }
        if (found.Count == 0) return new CandidateFunnel(new CandidateSet(group, [], empty), found, []);

        // No day where everyone is free (and the place is open): it can't happen, so it goes.
        var dated = found.Where(c => c.Facts.Date is not null).ToList();
        if (dated.Count == 0)
            return new CandidateFunnel(new CandidateSet(group, [], $"No day in your dates works for everyone{(kind == "restaurant" ? " while a restaurant is open and has room" : "")}."), found, dated);

        // Diet is a must: the place needs every dietary tag any member chose.
        var safe = dated.Where(c => group.DietNeeds.All(need => c.Facts.Tags.Contains(need, StringComparer.OrdinalIgnoreCase))).ToList();
        // Step-free access is a must too. A place that does not say stays, and the page says "not stated" so the group can ask.
        if (group.NeedsStepFree) safe = safe.Where(c => !HasStairs(c.Facts.Tags)).ToList();
        if (safe.Count == 0)
            return new CandidateFunnel(new CandidateSet(group, [], "No option meets all of the group’s requirements."), found, dated);

        return new CandidateFunnel(new CandidateSet(group, safe, null), found, dated);
    }

    internal static bool HasStairs(IReadOnlyCollection<string> tags) =>
        tags.Contains(WishCatalogue.Stairs, StringComparer.OrdinalIgnoreCase) && !tags.Contains(WishCatalogue.StepFree, StringComparer.OrdinalIgnoreCase);

    internal static List<Candidate> WithinSelectedRadii(IEnumerable<Candidate> options, IReadOnlyList<MemberWants> members)
    {
        var radii = members.Where(member => member.Origin != null && member.RadiusKm > 0).ToList();
        var result = new List<Candidate>();
        foreach (var candidate in options)
        {
            if (candidate.Facts.Location is not { } location || radii.Count == 0)
            {
                result.Add(candidate);
                continue;
            }
            var distances = radii.Select(member => (Distance: Geography.Kilometres(member.Origin!, location), member.RadiusKm)).ToList();
            if (distances.All(item => item.Distance <= item.RadiusKm))
                result.Add(candidate with { StraightLineKm = distances.Max(item => item.Distance) });
        }
        return result;
    }

    private async Task<GroupContext?> GroupAsync(int roomId, CancellationToken cancellationToken)
    {
        var room = await db.Rooms
            .AsNoTracking()
            .Where(r => r.Id == roomId)
            .Select(r => new
            {
                r.GatherType, r.StartDate, r.EndDate, r.Region, r.YoungestAge, r.WantsGuide,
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
                p.Budget, p.Area, p.Region, p.MaxDistance, p.DistanceUnit, p.OriginLatitude, p.OriginLongitude, p.WishFocus, p.NeedsStepFree,
                Wishes = p.PreferenceWishes.Select(w => new { w.Wanted, w.Tag.Kind, w.Tag.Name }).ToList(),
                Slots = p.PreferenceSlots.Select(s => new FreeSlot(s.AvailableOn, s.FromHour, s.ToHour)).ToList(),
                Choices = p.PreferenceChoices.Select(c => new
                {
                    c.Option.Question,
                    c.Option.Label,
                    // Setting tags (Indoor/Outdoor) belong to the setting check instead.
                    Tags = c.Option.OptionTags.Where(t => t.Tag.Kind != "setting").Select(t => new { t.Tag.Kind, t.Tag.Name }).ToList()
                }).ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var choices = answers.SelectMany(a => a.Choices).ToList();

        // A guide says how long a tour is. So on a guided trip the answer to "How long" is a wish and not a guess about the visit.
        var guided = room.GatherType == "tourism" && room.WantsGuide;

        // One entry per member, so the scorer can count who is happy. Diet answers are not interests:
        // they are a must, checked in FindAsync.
        var members = answers.Select(a => new MemberWants(
            a.Budget,
            a.Choices.Where(c => c.Question != DietQuestion).SelectMany(c => c.Tags).Where(tag => tag.Kind != "walking").Select(tag => tag.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            a.Choices.Where(c => SettingQuestions.Contains(c.Question)).Select(c => c.Label).Distinct().ToList(),
            a.Area, Geography.Point(a.OriginLatitude, a.OriginLongitude),
            a.DistanceUnit == "km" ? a.MaxDistance : null, a.Region,
            // An answer and a wish for the same thing are one entry, so nothing counts twice.
            Wants: a.Choices.Where(c => c.Question != DietQuestion && !a.Choices.Any(other => other.Question == c.Question && AnythingAnswers.Contains(other.Label)))
                .SelectMany(c => c.Tags).Select(tag => new Trait(tag.Kind, tag.Name))
                .Concat(!guided ? [] : a.Choices.Where(c => c.Question == "len").Select(c => new Trait("length", c.Label == "Half day" ? "Half day" : "Full day")))
                .Concat(a.Wishes.Where(w => w.Wanted).Select(w => new Trait(w.Kind, w.Name))).Distinct().ToList(),
            Avoids: a.Wishes.Where(w => !w.Wanted).Select(w => new Trait(w.Kind, w.Name)).ToList(),
            Matters: WishLabels.Priorities(a.WishFocus), Focus: WishLabels.Parse(a.WishFocus)))
            .ToList();

        var facts = new GroupFacts(
            room.StartDate,
            room.EndDate,
            room.GatherType == "tourism" ? null : room.City,
            answers.Count == 0 ? 0 : answers.Min(a => a.Budget),
            answers.Select(a => (IReadOnlyList<FreeSlot>)a.Slots).ToList(),
            members, Tourism: room.GatherType == "tourism");

        var dietNeeds = choices.Where(c => c.Question == DietQuestion).SelectMany(c => c.Tags).Select(tag => tag.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        return new GroupContext(roomId, room.GatherType, room.Region, Math.Max(1, room.Joined),
            TripMinutes(choices.Where(c => c.Question == "len").Select(c => c.Label)), facts, dietNeeds,
            answers.Any(a => a.NeedsStepFree), room.YoungestAge, guided);
    }

    // ---------- restaurants ----------

    private async Task<List<Candidate>> RestaurantsAsync(GroupContext group, DateOnly today, CancellationToken cancellationToken)
    {
        var (budget, size, first, last) = (group.Facts.LowestBudget, group.GroupSize, group.Facts.StartDate, group.Facts.EndDate);
        // Filters in SQL: visible partner, restaurant, and the average price of its visible, not sold-out dishes
        // at or below the budget. With an offer in these dates the exact price is checked below.
        var offers = db.GroupOffers.Where(RestaurantPrice.Counts).Where(o => o.StartsOn <= last && o.EndsOn >= first && (o.MinGroup == null || o.MinGroup <= size));
        var rows = await PartnerVisibility.PublicDirectory(db.Partners.AsNoTracking(), today)
            .Where(p => p.PartnerType == "restaurant" && p.AcceptGroups &&
                (p.MinGroup == null || p.MinGroup <= group.GroupSize) &&
                (p.MaxGroup == null || p.MaxGroup >= group.GroupSize) &&
                (p.TotalSeats == null || p.TotalSeats >= group.GroupSize))
            .Where(p => p.MenuItems.Any(m => m.Listing.Moderation == "visible" && !m.IsSoldOut))
            .Where(p => p.MenuItems.Where(m => m.Listing.Moderation == "visible" && !m.IsSoldOut).Average(m => m.Price) + p.MandatoryFeePerPerson <= budget ||
                offers.Any(o => o.PartnerId == p.Id))
            .Select(p => new
            {
                p.Id, p.Name, p.Area, p.Category, p.Description, p.Latitude, p.Longitude,
                City = p.City.Name,
                Dishes = p.MenuItems.Where(m => m.Listing.Moderation == "visible" && !m.IsSoldOut).Average(m => m.Price), Fee = p.MandatoryFeePerPerson,
                Hours = p.PartnerHours.Select(h => new OpeningHours(h.Weekday, h.IsClosed, h.OpensAt, h.ClosesAt)).ToList(),
                Closed = p.ClosedDays.Where(d => d.ClosedOn >= group.Facts.StartDate && d.ClosedOn <= group.Facts.EndDate).Select(d => d.ClosedOn).ToList(),
                Tags = p.PartnerTags.Select(t => t.Tag.Name).ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        if (rows.Count == 0) return [];
        var ids = rows.Select(p => p.Id).ToList();
        var seats = await SeatPlan.LoadAsync(db, ids, first, last, cancellationToken);
        var terms = (await offers.Where(o => ids.Contains(o.PartnerId)).Select(RestaurantPrice.Terms).ToListAsync(cancellationToken)).ToLookup(o => o.PartnerId);

        var found = new List<Candidate>();
        foreach (var p in rows)
        {
            var slot = MealSlot(group, seats[p.Id], p.Hours, p.Closed, (date, time) => RestaurantPrice.At(p.Dishes, p.Fee, terms[p.Id], date, time, size));
            var price = slot?.Price ?? new RestaurantPrice(p.Dishes, p.Fee, null);
            // Without a time this restaurant only stays when its normal price fits: then the time is the problem, not the price.
            if (price.PerPerson > budget) continue;
            var facts = new CandidateFacts(p.City, Math.Round(price.PerPerson, 2), slot?.Date, slot?.Start, seats[p.Id].VisitMinutes,
                p.Tags.Contains("Outdoor", StringComparer.OrdinalIgnoreCase), p.Tags, p.Area, Geography.Point(p.Latitude, p.Longitude), Offer: price.Offer);
            found.Add(new Candidate(p.Id, null, null, p.Name, p.Area, facts, p.Category ?? "Restaurant", p.Description));
        }
        return found;
    }

    /// <summary>
    /// The best time for a meal: everyone is free, the restaurant is open, enough of its Gather seats are free, and the price fits.
    /// With an offer the cheapest time wins; at the same price the earliest one does.
    /// </summary>
    private static (DateOnly Date, TimeOnly Start, RestaurantPrice Price)? MealSlot(GroupContext party, SeatPlan seats,
        IReadOnlyList<OpeningHours> hours, IReadOnlyCollection<DateOnly> closed, Func<DateOnly, TimeOnly, RestaurantPrice> priceAt)
    {
        var now = PartnerVisibility.AmmanNow();
        var slots = from window in SharedAvailability.Intersect(party.Facts.MemberSlots)
                    where window.Date >= party.Facts.StartDate && window.Date <= party.Facts.EndDate && !closed.Contains(window.Date)
                    from start in Starts(window, hours.FirstOrDefault(h => h.Weekday == (byte)window.Date.DayOfWeek)?.OpensAt)
                    where window.Date.ToDateTime(start) > now &&
                        SharedAvailability.Covers(party.Facts.MemberSlots, window.Date, start, seats.VisitMinutes) &&
                        IsOpen(hours, window.Date, start, seats.VisitMinutes) &&
                        !(seats.FreeDuring(window.Date, start) < party.GroupSize)
                    let price = priceAt(window.Date, start)
                    where price.PerPerson <= party.Facts.LowestBudget
                    orderby price.PerPerson, window.Date, start
                    select ((DateOnly, TimeOnly, RestaurantPrice)?)(window.Date, start, price);
        return slots.FirstOrDefault();

        // Every half hour, and the moment the doors open.
        static IEnumerable<TimeOnly> Starts(SharedWindow window, TimeOnly? opens) =>
            Enumerable.Range(window.FromHour * 2, (window.ToHour - window.FromHour) * 2).Select(half => new TimeOnly(half / 2, half % 2 * 30))
                .Concat(opens is { } door && door.Minute % 30 != 0 && door.Hour >= window.FromHour && door.Hour < window.ToHour ? [door] : []);
    }

    // ---------- activities ----------

    private async Task<List<Candidate>> ActivitiesAsync(GroupContext group, DateOnly today, CancellationToken cancellationToken, int? specificSession)
    {
        var (budget, size) = (group.Facts.LowestBudget, (short)group.GroupSize);
        var (start, end, youngest) = (group.Facts.StartDate, group.Facts.EndDate, group.YoungestAge);

        // Filters in SQL: visible activity partner -> visible listing -> active activity under the price cap and
        // group size -> open session inside the room's dates with enough free seats.
        var partners = PartnerVisibility.PublicDirectory(db.Partners.AsNoTracking(), today);
        var now = TimeOnly.FromDateTime(PartnerVisibility.AmmanNow());
        var available = from session in db.ActivitySessions
                        join partner in partners on session.Activity.Listing.PartnerId equals partner.Id
                        let activity = session.Activity
                        where partner.PartnerType == "activity" && partner.AcceptGroups && !partner.ClosedDays.Any(d => d.ClosedOn == session.SessionDate)
                            && activity.Listing.Kind == "activity"
                            && activity.Listing.Moderation == "visible" && activity.Status == "active"
                            && activity.Price + partner.MandatoryFeePerPerson <= budget && activity.MinGroup <= size && activity.MaxGroup >= size
                            && (youngest == null || activity.MinAge <= youngest)
                            && session.Status == "open" && session.SessionDate >= start && session.SessionDate <= end
                            && (session.SessionDate > today || (session.SessionDate == today && session.StartTime >= now))
                            && session.Capacity - session.SeatsBooked >= size
                        select new
                        {
                            PartnerId = partner.Id, PartnerName = partner.Name, partner.Area, partner.Latitude, partner.Longitude, City = partner.City.Name,
                            activity.ListingId, activity.Name, activity.Category, activity.Description, Price = activity.Price + partner.MandatoryFeePerPerson,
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
                var tags = WishCatalogue.ActivityWords(partnerTags[s.PartnerId], listingTags[s.ListingId], s.Category);
                var facts = new CandidateFacts(s.City, s.Price, s.SessionDate, s.StartTime, s.DurationMinutes,
                    tags.Contains("Outdoor", StringComparer.OrdinalIgnoreCase), tags, s.Area, Geography.Point(s.Latitude, s.Longitude));
                return (s.ListingId,
                    Candidate: new Candidate(s.PartnerId, null, s.SessionId, s.Name, s.Area, facts, s.Category, s.Description));
            });
        return BestActivitySessions(group.Facts, group.GroupSize,
            options.Where(x => specificSession == null || x.Candidate.SessionId == specificSession));
    }

    public static List<Candidate> BestActivitySessions(GroupFacts group, int joinedCount,
        IEnumerable<(int ListingId, Candidate Candidate)> options)
    {
        // A missing submission cannot count as availability.
        if (group.MemberSlots.Count != joinedCount) return [];

        return options
            .Where(x => x.Candidate.Facts.Date is DateOnly day &&
                x.Candidate.Facts.Start is TimeOnly start && day >= group.StartDate && day <= group.EndDate &&
                SharedAvailability.Covers(group.MemberSlots, day, start, x.Candidate.Facts.DurationMinutes))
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
        var (budget, region) = (group.Facts.LowestBudget, group.Region);
        var rows = await db.Places
            .AsNoTracking()
            .Where(p => p.Kind == "destination" && p.Status == "live")
            .Where(p => region == null || (p.City != null && p.City.Region == region))
            .Where(p => p.PriceFrom.HasValue && p.PriceFrom.Value + p.MandatoryFeePerPerson <= budget)
            .Select(p => new
            {
                p.Id, p.Name, p.Area, p.Category, p.Description, p.PriceLabel, p.Latitude, p.Longitude,
                City = p.City != null ? p.City.Name : "", Region = p.City != null ? p.City.Region : null,
                BasePrice = p.PriceFrom!.Value, Price = p.PriceFrom!.Value + p.MandatoryFeePerPerson,
                Tags = p.PlaceTags.Select(t => t.Tag.Name).ToList(), p.OpensAt, p.ClosesAt, p.ClosedWeekdays
            })
            .ToListAsync(cancellationToken);

        return rows.Where(p => p.BasePrice > 0 || CataloguePrice.IsExplicitlyFree(p.PriceLabel)).Select(p =>
        {
            var (date, start) = CommonSlot(group.Facts, group.TripMinutes, PlaceHours(p.OpensAt, p.ClosesAt, p.ClosedWeekdays));
            var facts = new CandidateFacts(p.City, p.Price, date, start, group.TripMinutes,
                p.Tags.Contains("Outdoor", StringComparer.OrdinalIgnoreCase) || p.Tags.Contains("Nature", StringComparer.OrdinalIgnoreCase),
                p.Tags, p.Area, Geography.Point(p.Latitude, p.Longitude), p.Region);
            return new Candidate(null, p.Id, null, p.Name, p.Area, facts, p.Category, p.Description);
        }).ToList();
    }

    /// <summary>The hours of a destination as one row per weekday; no rows when nobody entered them.</summary>
    internal static IReadOnlyList<OpeningHours> PlaceHours(TimeOnly? opens, TimeOnly? closes, byte closedDays) =>
        opens is null && closedDays == 0 ? [] : Enumerable.Range(0, 7).Select(day => new OpeningHours((byte)day, Weekdays.Has(closedDays, (DayOfWeek)day), opens, closes)).ToList();

    // ---------- shared helpers ----------

    public sealed record OpeningHours(byte Weekday, bool IsClosed, TimeOnly? OpensAt, TimeOnly? ClosesAt);

    /// <summary>
    /// Earliest common start that fits the entire visit and known opening hours.
    /// </summary>
    private static (DateOnly? Date, TimeOnly? Start) CommonSlot(GroupFacts facts, int minutes, IReadOnlyList<OpeningHours> hours,
        IReadOnlyCollection<DateOnly>? closed = null)
    {
        var now = PartnerVisibility.AmmanNow();
        foreach (var window in SharedAvailability.Intersect(facts.MemberSlots))
        {
            if (window.Date < facts.StartDate || window.Date > facts.EndDate) continue;
            if (window.Date < DateOnly.FromDateTime(now) || closed?.Contains(window.Date) == true) continue;
            var start = new TimeOnly(window.FromHour, 0);
            var today = hours.FirstOrDefault(h => h.Weekday == (byte)window.Date.DayOfWeek);
            if (today?.OpensAt is TimeOnly opens && opens > start) start = opens;
            if (SharedAvailability.Covers(facts.MemberSlots, window.Date, start, minutes) &&
                IsOpen(hours, window.Date, start, minutes))
                return (window.Date, start);
        }
        return (null, null);
    }

    /// <summary>Restaurants and activities stay in the room's city. Trips (and rooms with no city) are unchanged.</summary>
    public static List<Candidate> KeepRoomCity(string? roomCity, string kind, IEnumerable<Candidate> found) =>
        kind is "restaurant" or "activity" && !string.IsNullOrWhiteSpace(roomCity)
            ? found.Where(c => string.Equals(c.Facts.City?.Trim(), roomCity.Trim(), StringComparison.OrdinalIgnoreCase)).ToList()
            : found.ToList();

    internal async Task<HashSet<int>> EligibleSavedIdsAsync(int roomId, CancellationToken token)
    {
        var saved = await db.Recommendations.AsNoTracking().Where(r => r.RoomId == roomId && r.RequestId == null)
            .ToListAsync(token);
        if (saved.Count == 0) return [];
        var pool = (await FindAsync(roomId, token))?.Candidates ?? [];
        var result = new HashSet<int>();
        foreach (var row in saved)
        {
            var match = pool.FirstOrDefault(candidate => Matches(candidate, row));
            if (match is null && row.SessionId.HasValue)
                match = (await FunnelAsync(roomId, token, row.SessionId))?.Set.Candidates.FirstOrDefault(candidate => Matches(candidate, row));
            if (match is null && row.DepartureId.HasValue)
                match = (await FunnelAsync(roomId, token, null, row.DepartureId))?.Set.Candidates.FirstOrDefault(candidate => Matches(candidate, row));
            if (match is null) continue;
            if (row.SessionId.HasValue && (match.Facts.Date is not DateOnly day || match.Facts.Start is not TimeOnly start ||
                !RecommendationService.MatchesSavedSession(row.RuleScores, day, start, match.Facts.DurationMinutes))) continue;
            result.Add(row.Id);
        }
        return result;

        static bool Matches(Candidate candidate, Recommendation recommendation) =>
            candidate.PartnerId == recommendation.PartnerId && candidate.PlaceId == recommendation.PlaceId &&
            candidate.SessionId == recommendation.SessionId && candidate.TourId == recommendation.TourId &&
            candidate.DepartureId == recommendation.DepartureId;
    }

    /// <summary>Why the group cannot have this option at this time; null when it can.</summary>
    public async Task<string?> LockProblemAsync(int roomId, int? partnerId, int? placeId, int? sessionId,
        DateOnly date, TimeOnly start, string? savedScores, CancellationToken token, int? tourId = null, int? departureId = null)
    {
        const string gone = "This option is unavailable or the full visit no longer fits everyone’s hours.";
        if (date < PartnerVisibility.AmmanToday()) return gone;
        // Recheck the exact saved session, even if another session now scores higher.
        var set = (await FunnelAsync(roomId, token, sessionId, departureId))?.Set;
        var match = set?.Candidates.FirstOrDefault(c => c.PartnerId == partnerId &&
            c.PlaceId == placeId && c.SessionId == sessionId && c.TourId == tourId && c.DepartureId == departureId);
        if (set is null || match is null ||
            !SharedAvailability.Covers(set.Group.Facts.MemberSlots, date, start, match.Facts.DurationMinutes)) return gone;
        if (sessionId.HasValue) return match.Facts.Date == date && match.Facts.Start == start ? null : gone;
        if (tourId is int tour && partnerId is int guide)
            return await TourMatcher.ProblemAsync(db, guide, tour, departureId, date, start, set.Group.GroupSize, set.Group.Facts.LowestBudget, asked: true, token);
        if (partnerId is not int restaurant)
        {
            var open = await db.Places.Where(p => p.Id == placeId).Select(p => new { p.OpensAt, p.ClosesAt, p.ClosedWeekdays }).SingleAsync(token);
            return IsOpen(PlaceHours(open.OpensAt, open.ClosesAt, open.ClosedWeekdays), date, start, match.Facts.DurationMinutes) ? null : $"{match.Title} is closed for a part of that visit. Choose another time.";
        }
        if (await db.PartnerClosedDays.AnyAsync(d => d.PartnerId == partnerId && d.ClosedOn == date, token)) return gone;
        var hours = await db.PartnerHours.Where(h => h.PartnerId == partnerId)
            .Select(h => new OpeningHours(h.Weekday, h.IsClosed, h.OpensAt, h.ClosesAt)).ToListAsync(token);
        if (!IsOpen(hours, date, start, match.Facts.DurationMinutes)) return gone;

        if ((await SeatPlan.LoadAsync(db, restaurant, date, token)).FreeDuring(date, start) < set.Group.GroupSize)
            return $"{match.Title} has no room for your group at this time. Choose another time.";
        var price = await RestaurantPrice.CurrentAsync(db, restaurant, date, start, set.Group.GroupSize, token);
        if (price is null) return gone;
        // The group voted for a price with this offer, so the time has to be one when the offer applies.
        if (RecommendationService.SavedOffer(savedScores) is { } promised && price.Offer?.Percent is null or 0 &&
            await db.GroupOffers.Where(RestaurantPrice.Counts).AnyAsync(o => o.ListingId == promised.Id && o.EndsOn >= DateOnly.FromDateTime(PartnerVisibility.AmmanNow()), token))
            return $"“{promised.Title}” does not apply at this time. Choose the time Gather suggested, or another time in the offer.";
        return price.PerPerson <= set.Group.Facts.LowestBudget ? null : "The price at this time no longer fits everyone’s limit. Choose another time.";
    }

    /// <summary>
    /// partner_hours for that weekday (0 = Sunday, like DayOfWeek): not closed, open by the start, and still open at the end.
    /// No row means the hours are unknown: open. Closing at or before opening means after midnight.
    /// </summary>
    internal static bool IsOpen(IReadOnlyList<OpeningHours> hours, DateOnly day, TimeOnly start, int minutes)
    {
        var today = hours.FirstOrDefault(h => h.Weekday == (byte)day.DayOfWeek);
        if (today is null) return true;
        var from = start.ToTimeSpan().TotalMinutes;
        if (!today.IsClosed)
        {
            var opens = (today.OpensAt ?? TimeOnly.MinValue).ToTimeSpan().TotalMinutes;
            // Without a closing time only the start can be checked.
            var closes = today.ClosesAt?.ToTimeSpan().TotalMinutes ?? double.MaxValue;
            if (closes <= opens) closes += MinutesInDay;
            if (from >= opens && from + minutes <= closes) return true;
        }
        // Shortly after midnight the place may still be open from the evening before.
        var evening = hours.FirstOrDefault(h => h.Weekday == (byte)day.AddDays(-1).DayOfWeek);
        return evening is { IsClosed: false, OpensAt: { } opened, ClosesAt: { } closed } && closed <= opened &&
            from + minutes <= closed.ToTimeSpan().TotalMinutes;
    }

    private const int MinutesInDay = 24 * 60;

    /// <summary>The "len" answer: the most chosen length, the shorter one on a tie. Half day 240, Full day / Weekend 480.
    /// Nobody answered: half a day, because a long visit nobody asked for would remove times that do work.</summary>
    private static int TripMinutes(IEnumerable<string> lengths)
    {
        static int Minutes(string label) => label == "Half day" ? 240 : 480;
        var chosen = lengths.GroupBy(l => l)
            .OrderByDescending(g => g.Count()).ThenBy(g => Minutes(g.Key))
            .Select(g => g.Key).FirstOrDefault();
        return chosen is null ? 240 : Minutes(chosen);
    }

}
