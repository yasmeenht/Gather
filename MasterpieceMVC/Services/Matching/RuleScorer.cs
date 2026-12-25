namespace MasterpieceMVC.Services.Matching;

/// <summary>One free day of one member.</summary>
public record FreeSlot(DateOnly Date, int FromHour, int ToHour);

/// <summary>What one member asked for. Kept per member so the scorer can count who is happy.</summary>
public record MemberWants(
    decimal Budget,                                // JD per person
    IReadOnlyCollection<string> Interests,         // tag names from their chips (option_tags)
    IReadOnlyCollection<string> Settings,         // "Indoor", "Outdoor", "Either"; empty = no answer
    string? Area = null, MapPoint? Origin = null, int? RadiusKm = null, string? Region = null,
    // Version 2: answers and confirmed wishes together, each thing once. Matters = scoring categories with priority.
    IReadOnlyCollection<Trait>? Wants = null, IReadOnlyCollection<Trait>? Avoids = null,
    IReadOnlyCollection<string>? Matters = null,
    IReadOnlyDictionary<string, string>? Focus = null);     // version 1: the saved priority labels

/// <summary>What the whole group wants. Built by CandidateService from SQL.</summary>
public record GroupFacts(
    DateOnly StartDate,
    DateOnly EndDate,
    string? City,                                  // null for trips
    decimal LowestBudget,                          // JD per person, for messages and the price cap
    IReadOnlyList<IReadOnlyList<FreeSlot>> MemberSlots,   // one list per submitted member
    IReadOnlyList<MemberWants> Members, bool Tourism = false);           // one entry per submitted member

/// <summary>One option: a session, a restaurant at a proposed time, or a destination.</summary>
public record CandidateFacts(
    string City,
    decimal PricePerPerson,
    DateOnly? Date,                                // null = no date fits
    TimeOnly? Start,
    int DurationMinutes,
    bool Outdoor,
    IReadOnlyCollection<string> Tags, string? Area = null, MapPoint? Location = null, string? Region = null,
    BillOffer? Offer = null);                      // already taken off PricePerPerson

public record ScoreResult(int Score, IReadOnlyList<string> Reasons, IReadOnlyDictionary<string, int> Parts, double? Exact = null);

/// <summary>
/// Scoring, version 1. It runs only with "Matching:Scoring" = 1, to compare it with GroupScorer.
/// Exercise 7, with partial credit: each check earns its points × a fit from 0 to 1, so a place that suits
/// more members (or costs less) scores higher. Group facts + one candidate in, 0 to 100 out. No database inside.
/// </summary>
public static class RuleScorer
{
    public const int Base = 5;

    // In budget: fit runs from 1 (free) down to this floor (exactly the budget).
    private const double InBudgetFloor = 0.4;

    public static ScoreResult Score(GroupFacts group, CandidateFacts candidate) =>
        Score(group, candidate, RoomMaxima.Defaults);

    public static ScoreResult Score(GroupFacts group, CandidateFacts candidate, IReadOnlyDictionary<string, int> maxima)
    {
        var interests = InterestsFit(group, candidate);
        var setting = SettingFit(group, candidate);

        // One row per check: its name, its points, the fit (0..1), did it pass, the reason if yes, the reason if no.
        var checks = new (string Name, int Points, double Fit, bool Ok, string Yes, string No)[]
        {
            Check("dates",     maxima["dates"], InDates(group, candidate) ? 1 : 0, "Within your dates", "Outside your dates"),
            Check("hours",     maxima["hours"], HoursFit(group, candidate),         "Fits everyone's hours", "Not everyone is free then"),
            ("budget",         maxima["budget"], BudgetFit(group, candidate), candidate.PricePerPerson <= group.LowestBudget,
                                   "Within your budget", "Over your budget"),
            Check("city",      maxima["city"], LocationFit(group, candidate),
                group.Tourism ? "Matches the trip region preferences" :
                group.Members.Any(m => !string.IsNullOrWhiteSpace(m.Area)) ? "Matches preferred neighbourhoods" :
                string.IsNullOrWhiteSpace(group.City) ? "No city restriction" : "In your city",
                group.Tourism ? "Outside a preferred trip region" :
                SameCity(group, candidate) ? "Does not match all preferred neighbourhoods" :
                string.IsNullOrWhiteSpace(candidate.City) ? "City unknown" : "In another city"),
            ("interests",      maxima["interests"], interests, interests >= 0.5, "Matches your interests", "Not one of your interests"),
            ("setting",        maxima["setting"], setting, setting >= 0.5, "The setting you wanted", "Not the setting you wanted")
        };

        // Points earned = points × fit, rounded. The total is the base plus every part.
        var parts = new Dictionary<string, int> { ["base"] = Base };
        foreach (var check in checks)
        {
            parts[check.Name] = (int)Math.Round(check.Points * check.Fit, MidpointRounding.AwayFromZero);
        }
        var score = parts.Values.Sum();

        // Reasons: what failed first (the group should know), then what passed; three at most.
        var reasons = checks.Where(check => !check.Ok).Select(check => check.No)
            .Concat(checks.Where(check => check.Ok).Select(check => check.Yes))
            .Take(3)
            .ToList();

        return new ScoreResult(score, reasons, parts);
    }

    // A check passes only with a full fit (dates, hours, city).
    private static (string, int, double, bool, string, string) Check(string name, int points, double fit, string yes, string no) =>
        (name, points, fit, fit >= 1, yes, no);

    // A shared day requires an actual slot from every member. Hours are scored separately.
    public static bool IsOnSharedFreeDay(DateOnly day, IReadOnlyList<IReadOnlyList<FreeSlot>> memberSlots) =>
        memberSlots.Count > 0 && memberSlots.All(slots => slots.Any(slot => slot.Date == day));

    private static bool InDates(GroupFacts group, CandidateFacts candidate) =>
        candidate.Date is DateOnly day && day >= group.StartDate && day <= group.EndDate &&
        IsOnSharedFreeDay(day, group.MemberSlots);

    // Hours: the share of members with a slot on that day covering the whole visit (start to start + duration).
    private static double HoursFit(GroupFacts group, CandidateFacts candidate)
    {
        if (candidate.Date is not DateOnly day || candidate.Start is not TimeOnly start) return 0;
        if (group.MemberSlots.Count == 0) return 0;

        return Share(group.MemberSlots, slots =>
            SharedAvailability.Covers([slots], day, start, candidate.DurationMinutes));
    }

    // Budget: each member's own fit, and the tightest member decides (the one who can spend least).
    private static double BudgetFit(GroupFacts group, CandidateFacts candidate)
    {
        var budgets = group.Members.Select(m => m.Budget).Where(b => b > 0).ToList();
        if (budgets.Count == 0)
        {
            if (group.LowestBudget <= 0) return 1;     // nobody set a budget
            budgets.Add(group.LowestBudget);
        }

        return budgets.Min(budget =>
        {
            var used = (double)(candidate.PricePerPerson / budget);      // 0.5 = half the budget
            if (used <= 1) return 1 - (1 - InBudgetFloor) * used;          // 1.0 free … 0.4 at the budget
            return 0;
        });
    }

    private static double LocationFit(GroupFacts group, CandidateFacts candidate)
    {
        if (!SameCity(group, candidate)) return 0;
        if (group.Tourism)
        {
            var regions = group.Members.Select(m => Geography.RegionKey(m.Region) ?? Geography.RegionKey(m.Area))
                .OfType<string>().ToList();
            return Share(regions, region => region == Geography.RegionKey(candidate.Region));
        }
        var preferred = group.Members.Select(m => Geography.AreaKey(m.Area)).Where(area => area.Length != 0).ToList();
        var area = Geography.AreaKey(candidate.Area);
        return Share(preferred, choice => choice == area);
    }

    // City: no city wanted (trips), or the same city, ignoring case.
    private static bool SameCity(GroupFacts group, CandidateFacts candidate) =>
        string.IsNullOrWhiteSpace(group.City) ||
        string.Equals(group.City.Trim(), candidate.City?.Trim(), StringComparison.OrdinalIgnoreCase);

    // Interests: the share of members who get at least one of their interests. No interests = happy anywhere.
    private static double InterestsFit(GroupFacts group, CandidateFacts candidate) =>
        Share(group.Members, member =>
            member.Interests.Count == 0 ||
            candidate.Tags.Any(tag => member.Interests.Contains(tag, StringComparer.OrdinalIgnoreCase)));

    // Setting: the share of members with no answer, "Either", or the one that matches indoor/outdoor.
    private static double SettingFit(GroupFacts group, CandidateFacts candidate) =>
        Share(group.Members, member =>
            member.Settings.Count == 0 ||
            member.Settings.Contains("Either", StringComparer.OrdinalIgnoreCase) ||
            member.Settings.Contains(candidate.Outdoor ? "Outdoor" : "Indoor", StringComparer.OrdinalIgnoreCase));

    // Share of items that pass; an empty group counts as everyone happy.
    private static double Share<T>(IReadOnlyCollection<T> items, Func<T, bool> pass) =>
        items.Count == 0 ? 1 : (double)items.Count(pass) / items.Count;
}
