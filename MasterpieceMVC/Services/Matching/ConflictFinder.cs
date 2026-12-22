using System.Globalization;

namespace MasterpieceMVC.Services.Matching;

/// <summary>
/// One true fact about why a group is stuck. Numbers are C# values; Title/Text are the template wording.
/// Adds = how many more places would pass if this one thing changed (null when it cannot be counted).
/// </summary>
public sealed record ConflictFact(string Id, string Type, string Title, string Text, IReadOnlyList<int> Numbers, int? Adds);

/// <summary>C09: finds the conflicts in a candidate funnel. Pure, no database, never names a member.</summary>
public static class ConflictFinder
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    public const decimal SpreadLimit = 1.5m;

    public static IReadOnlyList<ConflictFact> Find(CandidateFunnel funnel)
    {
        var facts = new List<ConflictFact>();
        var group = funnel.Set.Group;
        var members = group.Facts.MemberSlots;
        var total = members.Count;
        var safe = funnel.Set.Candidates.Count;

        // 1. No day everyone is free.
        if (total > 1 && !SharedDays(group.Facts).Any())
        {
            var best = BestDay(group.Facts);
            // A changed date still needs suitable opening hours, capacity and dietary coverage.
            facts.Add(best is { } day
                ? new ConflictFact("time", "noSharedTime", "No day works for everyone",
                    $"The most people free on one day is {day.Count} of {total}, on {day.Date.ToString("dddd, MMMM d", En)}.",
                    [day.Count, total], null)
                : new ConflictFact("time", "noSharedTime", "No day works for everyone",
                    $"None of the {total} people share a free day in the room’s dates.", [total], null));
        }

        if (total > 1 && SharedDays(group.Facts).Any() &&
            !SharedAvailability.Intersect(members).Any(w => w.Date >= group.Facts.StartDate && w.Date <= group.Facts.EndDate))
            facts.Add(new ConflictFact("time", "noSharedTime", "No overlapping hours",
                "Members share a day but their available hours do not overlap.", [], null));

        // 2. A diet rules out most of the places that otherwise fit.
        if (group.DietNeeds.Count > 0 && funnel.Dated.Count > 0 && safe * 2 < funnel.Dated.Count)
        {
            foreach (var diet in group.DietNeeds.Order(StringComparer.OrdinalIgnoreCase))
            {
                var withoutThis = funnel.Dated.Count(c => group.DietNeeds
                    .Where(need => !need.Equals(diet, StringComparison.OrdinalIgnoreCase))
                    .All(need => c.Facts.Tags.Contains(need, StringComparer.OrdinalIgnoreCase)));
                var adds = withoutThis - safe;
                if (adds <= 0) continue;
                // "safe" counts places meeting every diet. It is not the count for this tag alone.
                // A missing required tag never becomes a guaranteed extra option.
                var matching = funnel.Dated.Count(c => c.Facts.Tags.Contains(diet, StringComparer.OrdinalIgnoreCase));
                facts.Add(new ConflictFact($"diet-{diet.ToLowerInvariant()}", "diet", $"{diet} availability",
                    $"{matching} of {funnel.Dated.Count} places that fit your dates list {diet}.",
                    [matching, funnel.Dated.Count], null));
            }
        }

        // 3. Budgets far apart: the lowest one sets the price cap for everyone.
        var budgets = group.Facts.Members.Select(m => m.Budget).Where(b => b > 0).ToList();
        if (budgets.Count > 1 && budgets.Min() is var low && budgets.Max() is var high && high > low * SpreadLimit)
        {
            facts.Add(new ConflictFact("budget", "budgetSpread", "Budgets are far apart",
                $"Budgets go from {low.ToString("0.##", En)} to {high.ToString("0.##", En)} JD per person. The price limit is {low.ToString("0.###", En)} JD.",
                [Whole(low), Whole(high), Whole(low)], null));
        }

        // A new room is available if the group chooses to change locked requirements.
        if (safe == 0 && funnel.Priced.Count == 0 && group.Facts.LowestBudget > 0)
            facts.Add(new ConflictFact("limit", "budgetLimit", "Review the group’s requirements",
                "If everyone agrees to change the budget or location, start a new Gather with those requirements.", [], null));

        // 4. Fewer than three options in the end.
        if (safe < 3)
            facts.Add(new ConflictFact("few", "fewCandidates", safe == 0 ? "No place fits yet" : $"Only {safe} {(safe == 1 ? "place fits" : "places fit")}",
                $"{safe} of {funnel.Priced.Count} places in your price range pass every check.", [safe, funnel.Priced.Count], null));

        return facts;
    }

    private static int Whole(decimal value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static IEnumerable<DateOnly> SharedDays(GroupFacts facts) =>
        facts.MemberSlots.Count == 0 ? [] : facts.MemberSlots
            .Select(slots => slots.Where(s => s.FromHour < s.ToHour).Select(s => s.Date).ToHashSet())
            .Aggregate((shared, next) => { shared.IntersectWith(next); return shared; })
            .Where(d => d >= facts.StartDate && d <= facts.EndDate);

    private static (DateOnly Date, int Count)? BestDay(GroupFacts facts)
    {
        var counts = facts.MemberSlots
            .SelectMany(slots => slots.Where(s => s.FromHour < s.ToHour && s.Date >= facts.StartDate && s.Date <= facts.EndDate)
                .Select(s => s.Date).Distinct())
            .GroupBy(d => d).Select(g => (Date: g.Key, Count: g.Count()))
            .OrderByDescending(x => x.Count).ThenBy(x => x.Date).ToList();
        return counts.Count == 0 ? null : counts[0];
    }
}
