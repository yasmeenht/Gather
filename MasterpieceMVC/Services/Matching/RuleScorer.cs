namespace MasterpieceMVC.Services.Matching;

/// <summary>One free day of one member.</summary>
public record FreeSlot(DateOnly Date, int FromHour, int ToHour);

/// <summary>What the whole group wants. Built by CandidateService from SQL.</summary>
public record GroupFacts(
    DateOnly StartDate,
    DateOnly EndDate,
    string? City,                                  // null for trips
    decimal LowestBudget,                          // JD per person
    IReadOnlyList<IReadOnlyList<FreeSlot>> MemberSlots,   // one list per submitted member
    IReadOnlyCollection<string> Interests,         // tag names from the chips (option_tags)
    IReadOnlyCollection<string> Settings);         // "Indoor", "Outdoor", "Either"

/// <summary>One option: a session, a restaurant at a proposed time, or a destination.</summary>
public record CandidateFacts(
    string City,
    decimal PricePerPerson,
    DateOnly? Date,                                // null = no date fits
    TimeOnly? Start,
    int DurationMinutes,
    bool Outdoor,
    IReadOnlyCollection<string> Tags);

public record ScoreResult(int Score, IReadOnlyList<string> Reasons, IReadOnlyDictionary<string, int> Parts);

/// <summary>Exercise 7: group facts + one candidate in, a score from 0 to 100 and the reasons out. No database inside.</summary>

public static class RuleScorer
{
    public const int Base = 5;

    // Exercise 7 (written by the project owner).
    public static ScoreResult Score(GroupFacts group, CandidateFacts candidate)
    {
        // One row per check: its name, its points, did it pass, the reason if yes, the reason if no.
        var checks = new (string Name, int Points, bool Ok, string Yes, string No)[]
        {
            ("dates",     20, InDates(group, candidate),      "Within your dates",       "Outside your dates"),
            ("hours",     20, FitsEveryone(group, candidate), "Fits everyone's hours",   "Not everyone is free then"),
            ("budget",    15, candidate.PricePerPerson <= group.LowestBudget, "Within your budget", "Over your budget"),
            ("city",      15, SameCity(group, candidate),     "In your city",            "In another city"),
            ("interests", 15, MatchesInterests(group, candidate), "Matches your interests", "Not one of your interests"),
            ("setting",   10, MatchesSetting(group, candidate),   "The setting you wanted", "Not the setting you wanted")
        };

        // Start from the base, then add the points of every check that passed.
        var score = Base;
        foreach (var check in checks)
        {
            if (check.Ok) score += check.Points;
        }

        // Reasons: what failed first (the group should know), then what passed; three at most.
        var reasons = checks.Where(check => !check.Ok).Select(check => check.No)
            .Concat(checks.Where(check => check.Ok).Select(check => check.Yes))
            .Take(3)
            .ToList();

        // Parts for the scores JSON: points earned per check (0 when it failed), plus the base.
        var parts = new Dictionary<string, int> { ["base"] = Base };
        foreach (var check in checks)
        {
            parts[check.Name] = check.Ok ? check.Points : 0;
        }

        return new ScoreResult(score, reasons, parts);
    }

    // Dates: the candidate's date is between the room's start and end. No date at all fails.
    private static bool InDates(GroupFacts group, CandidateFacts candidate) =>
        candidate.Date is DateOnly day && day >= group.StartDate && day <= group.EndDate;

    // Hours: every member has a slot on the candidate's day that covers its whole time: start to start + duration.
    private static bool FitsEveryone(GroupFacts group, CandidateFacts candidate)
    {
        if (candidate.Date is not DateOnly day || candidate.Start is not TimeOnly start) return false;

        var startMinutes = start.Hour * 60 + start.Minute;
        var endMinutes = startMinutes + candidate.DurationMinutes;

        return group.MemberSlots.All(memberSlots => memberSlots.Any(slot =>
            slot.Date == day &&
            startMinutes >= slot.FromHour * 60 &&
            endMinutes <= slot.ToHour * 60));
    }

    // City: no city wanted (trips), or the same city, ignoring case.
    private static bool SameCity(GroupFacts group, CandidateFacts candidate) =>
        string.IsNullOrWhiteSpace(group.City) ||
        string.Equals(group.City.Trim(), candidate.City?.Trim(), StringComparison.OrdinalIgnoreCase);

    // Interests: none wanted, or at least one of the candidate's tags is wanted.
    private static bool MatchesInterests(GroupFacts group, CandidateFacts candidate) =>
        group.Interests.Count == 0 ||
        candidate.Tags.Any(tag => group.Interests.Contains(tag, StringComparer.OrdinalIgnoreCase));

    // Setting: none chosen, "Either", or the one that matches indoor/outdoor.
    private static bool MatchesSetting(GroupFacts group, CandidateFacts candidate)
    {
        if (group.Settings.Count == 0 || group.Settings.Contains("Either", StringComparer.OrdinalIgnoreCase)) return true;
        return group.Settings.Contains(candidate.Outdoor ? "Outdoor" : "Indoor", StringComparer.OrdinalIgnoreCase);
    }
}
