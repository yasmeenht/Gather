using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;

namespace MasterpieceMVC.Services.Tours;

/// <summary>Finds the guided tours a group can really book: the full price, the guide's time and everyone's time all fit.</summary>
public static class TourMatcher
{
    /// <summary>The tours that fit, and when there are none, the plain reason. No reason names a member or a number they typed.</summary>
    public static async Task<(List<Candidate> Found, string? WhyNone)> FindAsync(GatherDbContext db, GroupContext group, DateOnly today, CancellationToken token, int? departureId = null)
    {
        var tours = await TourFacts.LoadAsync(TourFacts.Offered(db, today), token);
        if (tours.Count == 0) return ([], "No guide offers a tour right now.");

        var near = tours.Where(tour => group.Region is null || tour.Places.Any(place => place.Region == group.Region)).ToList();
        if (near.Count == 0) return ([], "No guided tour visits the region you chose.");

        var sized = near.Where(tour => group.GroupSize >= tour.MinGroup && group.GroupSize <= tour.MaxGroup).ToList();
        if (sized.Count == 0) return ([], $"{Count(near.Count)} the region, but none takes a group of {group.GroupSize}.");

        var priced = sized.Where(tour => tour.Price?.PerPerson(group.GroupSize) <= group.Facts.LowestBudget).ToList();
        if (priced.Count == 0)
            return ([], sized.All(tour => tour.Price is null) ? "The full price of these tours is not known yet, so Gather does not suggest them."
                : "The full price of every tour, with the guide and the entry fees, is above someone’s limit.");

        var (first, last) = (group.Facts.StartDate, group.Facts.EndDate);
        var diaries = await GuideDiary.LoadAsync(db, priced.Select(tour => tour.GuideId).Distinct().ToList(), first, last, token);
        var found = priced.Select(tour => Candidate(tour, group, tour.FixedDates ? Departure(tour, diaries[tour.GuideId], group, departureId) : Private(tour, diaries[tour.GuideId], group)))
            .OfType<Candidate>().ToList();
        return found.Count > 0 ? (found, null) : ([], "Tours fit your group and your price, but no guide is free for a whole tour when all of you are.");
    }

    private static Candidate? Candidate(TourFacts tour, GroupContext group, (DateOnly Date, TimeOnly Start, int? DepartureId)? slot)
    {
        if (slot is not { } when) return null;
        var start = tour.Places[0];
        var tags = tour.Tags;
        var region = tour.Places.Any(place => place.Region == group.Region) ? group.Region : start.Region;
        var facts = new CandidateFacts(start.City ?? "", tour.Price!.PerPerson(group.GroupSize), when.Date, when.Start, tour.Minutes,
            tags.Contains("Outdoor", StringComparer.OrdinalIgnoreCase), tags, start.Area, start.Point, region);
        return new Candidate(tour.GuideId, null, null, tour.Name, tour.Route.Length <= 140 ? tour.Route : tour.Route[..139] + "…", facts, "Guided tour", tour.Summary, TourId: tour.Id, DepartureId: when.DepartureId);
    }

    /// <summary>The first half hour when everyone, the guide and the places are free.</summary>
    private static (DateOnly, TimeOnly, int?)? Private(TourFacts tour, GuideDiary diary, GroupContext group)
    {
        var facts = group.Facts;
        foreach (var window in SharedAvailability.Intersect(facts.MemberSlots).Where(window => window.Date >= facts.StartDate && window.Date <= facts.EndDate))
            for (var half = window.FromHour * 2; half < window.ToHour * 2; half++)
            {
                var start = new TimeOnly(half / 2, half % 2 * 30);
                if (SharedAvailability.Covers(facts.MemberSlots, window.Date, start, tour.Minutes) &&
                    tour.OpenDuring(window.Date, start) && diary.Problem(window.Date, start, tour.Minutes) is null)
                    return (window.Date, start, null);
            }
        return null;
    }

    private static (DateOnly, TimeOnly, int?)? Departure(TourFacts tour, GuideDiary diary, GroupContext group, int? wanted) =>
        diary.Departures.Where(row => row.TourId == tour.Id && (wanted is null || row.Id == wanted) && row.Free >= group.GroupSize &&
                row.Date >= group.Facts.StartDate && row.Date <= group.Facts.EndDate && row.Date.ToDateTime(row.Start) > PartnerVisibility.AmmanNow() &&
                !diary.ClosedDays.Contains(row.Date) && tour.OpenDuring(row.Date, row.Start) &&
                SharedAvailability.Covers(group.Facts.MemberSlots, row.Date, row.Start, tour.Minutes))
            .OrderBy(row => row.Date).ThenBy(row => row.Start).Select(row => ((DateOnly, TimeOnly, int?)?)(row.Date, row.Start, row.Id)).FirstOrDefault();

    /// <summary>
    /// Why this group cannot take this tour at this time; null when it can. Used at the lock, when the request is sent and when the guide
    /// confirms. The caller of a confirmation holds the lock on the guide's row, so two groups cannot get the same time or seats.
    /// </summary>
    public static async Task<string?> ProblemAsync(GatherDbContext db, int guideId, int tourId, int? departureId, DateOnly date, TimeOnly start,
        int people, decimal limitPerPerson, bool asked, CancellationToken token, int? promisedMinutes = null)
    {
        const string gone = "This tour is no longer offered.";
        if (await TourFacts.FindAsync(db, tourId, token) is not { } tour || tour.GuideId != guideId) return gone;
        // A guide may still confirm a tour they paused, but a group can only ask for one that is offered.
        if (asked && !TourFacts.Offered(db, PartnerVisibility.AmmanToday()).Any(row => row.ListingId == tourId)) return gone;
        if (tour.FixedDates != departureId.HasValue) return "The guide changed how this tour is booked.";
        if (people < tour.MinGroup || people > tour.MaxGroup) return $"This tour takes groups of {tour.MinGroup} to {tour.MaxGroup}.";
        // A group that already asked keeps the price it was shown.
        if (asked && tour.Price is null) return "The full price of this tour is not known at the moment.";
        if (asked && tour.Price!.PerPerson(people) > limitPerPerson) return "The full price of this tour is now above the group’s limit.";
        if (!tour.OpenDuring(date, start)) return "A place on this tour is closed at that time.";
        if (await GuideDiary.LoadAsync(db, guideId, date, token) is not { } diary) return gone;
        if (departureId is not { } id) return diary.Problem(date, start, promisedMinutes ?? tour.Minutes, asked);

        var departure = diary.Departures.SingleOrDefault(row => row.Id == id && row.TourId == tourId);
        if (departure is null || departure.Date != date || departure.Start != start) return "This date of the tour is no longer open.";
        if (date.ToDateTime(start) <= PartnerVisibility.AmmanNow()) return "This time has already passed.";
        if (diary.ClosedDays.Contains(date)) return "The guide takes no bookings on this day.";
        return departure.Free >= people ? null : $"Only {Math.Max(0, departure.Free)} seats are free on this date, and the group needs {people}.";
    }

    private static string Count(int tours) => tours == 1 ? "1 guided tour visits" : $"{tours} guided tours visit";
}
