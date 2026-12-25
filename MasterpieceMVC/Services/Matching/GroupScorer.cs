namespace MasterpieceMVC.Services.Matching;

/// <summary>How the top 3 is scored. "Matching:Scoring" = 2 (default), or 1 for the older RuleScorer.</summary>
public sealed class MatchingOptions
{
    public int Scoring { get; set; } = 2;
}

/// <summary>
/// Scoring, version 2. Every member gets ONE satisfaction value from 0 to 1 for an option. So a long wish never counts
/// more than a short one. The group value is 70% the average and 30% the least satisfied member.
/// Dates and hours earn no points: an option that does not fit everyone's time is removed before scoring.
/// Facts in, points out: no database, no AI.
/// </summary>
public static class GroupScorer
{
    public const int Base = 5, Points = 95;
    public const double AverageShare = 0.7, LowestShare = 0.3;

    /// <summary>Extra points a member can move to what matters most to them. They count only in that member's own value.</summary>
    public const double PriorityPoints = 20;
    private const double InBudgetFloor = 0.4;     // exactly the budget; a free option gets 1

    public static readonly IReadOnlyDictionary<string, int> Weights = new Dictionary<string, int>
    {
        ["budget"] = 25, ["city"] = 15, ["interests"] = 40, ["setting"] = 15
    };

    /// <summary>One member's value for one option, and how much of it came from each category.</summary>
    public sealed record MemberValue(double Value, IReadOnlyDictionary<string, double> Parts);

    public static ScoreResult Score(GroupFacts group, CandidateFacts option)
    {
        var members = Members(group, option);
        if (members.Count == 0) return new ScoreResult(Base, [], new Dictionary<string, int> { ["base"] = Base }, Base);
        var lowest = members.MinBy(member => member.Value)!;

        // Average and lowest are both sums over the categories, so the points of the categories add up to the score.
        var exact = Weights.Keys.ToDictionary(key => key, key =>
            Points * (AverageShare * members.Average(member => member.Parts[key]) + LowestShare * lowest.Parts[key]));
        var parts = Round(exact);
        parts["base"] = Base;
        return new ScoreResult(parts.Values.Sum(), [], parts, Base + exact.Values.Sum());
    }

    public static IReadOnlyList<MemberValue> Members(GroupFacts group, CandidateFacts option) =>
        group.Members.Select(member =>
        {
            var weights = WeightsOf(member);
            var fits = new Dictionary<string, double>
            {
                ["budget"] = BudgetFit(member, option), ["city"] = AreaFit(member, group, option),
                ["interests"] = InterestsFit(member, option), ["setting"] = SettingFit(member, option)
            };
            var parts = fits.ToDictionary(fit => fit.Key, fit => fit.Value * weights[fit.Key]);
            return new MemberValue(parts.Values.Sum(), parts);
        }).ToList();

    /// <summary>The member's own weights. They always add up to 1, whatever the member gives priority to.</summary>
    internal static IReadOnlyDictionary<string, double> WeightsOf(MemberWants member)
    {
        var chosen = (member.Matters ?? []).Where(Weights.ContainsKey).Distinct().ToList();
        var total = Points + (chosen.Count > 0 ? PriorityPoints : 0);
        return Weights.ToDictionary(weight => weight.Key, weight =>
            (weight.Value + (chosen.Contains(weight.Key) ? PriorityPoints / chosen.Count : 0)) / total);
    }

    // The same line as version 1, but against each member's own budget: 1 when free, 0.4 at the budget, 0 above it.
    private static double BudgetFit(MemberWants member, CandidateFacts option)
    {
        if (member.Budget <= 0) return 1;
        var used = (double)(option.PricePerPerson / member.Budget);
        return used <= 1 ? 1 - (1 - InBudgetFloor) * used : 0;
    }

    private static double AreaFit(MemberWants member, GroupFacts group, CandidateFacts option)
    {
        if (group.Tourism)
        {
            var region = Geography.RegionKey(member.Region) ?? Geography.RegionKey(member.Area);
            return region is null || region == Geography.RegionKey(option.Region) ? 1 : 0;
        }
        var area = Geography.AreaKey(member.Area);
        return area.Length == 0 || area == Geography.AreaKey(option.Area) ? 1 : 0;
    }

    /// <summary>
    /// The average over the kinds this member said something about (food, style, effort …). No wish: happy with anything.
    /// What a place does not state counts as "no match". Something the member wants to avoid takes away up to half.
    /// </summary>
    internal static double InterestsFit(MemberWants member, CandidateFacts option)
    {
        bool Has(Trait trait) => option.Tags.Contains(trait.Name, StringComparer.OrdinalIgnoreCase);
        var avoids = (member.Avoids ?? []).Where(trait => trait.Kind != "setting").Distinct().ToList();
        var kinds = (member.Wants ?? []).Where(trait => trait.Kind != "setting").Except(avoids)
            .GroupBy(trait => trait.Kind)
            .Select(kind =>
            {
                var matched = kind.Count(Has);
                if (matched == 0) return 0;
                // Several wishes of one kind: the first match earns half, and the rest is the share that matched.
                return WishCatalogue.OneIsEnough(kind.Key) ? 1 : 0.5 + 0.5 * matched / kind.Count();
            }).ToList();

        var value = kinds.Count == 0 ? 1 : kinds.Average();
        return avoids.Count == 0 ? value : value * (1 - 0.5 * avoids.Count(Has) / avoids.Count);
    }

    internal static double SettingFit(MemberWants member, CandidateFacts option)
    {
        HashSet<string> Names(IEnumerable<Trait>? traits) => (traits ?? [])
            .Where(trait => trait.Kind == "setting").Select(trait => trait.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var avoids = Names(member.Avoids);
        var wants = Names(member.Wants);
        wants.UnionWith(member.Settings);
        wants.ExceptWith(avoids);
        var either = wants.Contains("Either") || wants.Contains("Indoor") && wants.Contains("Outdoor");
        if (avoids.Count == 0 && (wants.Count == 0 || either)) return 1;

        var offers = option.Tags.Where(tag => tag.Equals("Indoor", StringComparison.OrdinalIgnoreCase) ||
            tag.Equals("Outdoor", StringComparison.OrdinalIgnoreCase)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (option.Outdoor) offers.Add("Outdoor");
        // A place that does not say is not a match. For "please not outdoors" it stays half open.
        if (offers.Count == 0) return wants.Count > 0 && !either ? 0 : 0.5;
        return offers.Any(offer => !avoids.Contains(offer) && (wants.Count == 0 || either || wants.Contains(offer))) ? 1 : 0;
    }

    // Whole points that still add up: the categories with the largest remainder get the points that rounding lost.
    private static Dictionary<string, int> Round(Dictionary<string, double> exact)
    {
        var whole = exact.ToDictionary(part => part.Key, part => (int)Math.Floor(part.Value));
        var missing = (int)Math.Round(exact.Values.Sum(), MidpointRounding.AwayFromZero) - whole.Values.Sum();
        foreach (var part in exact.OrderByDescending(part => part.Value - Math.Floor(part.Value)).ThenBy(part => part.Key).Take(missing))
            whole[part.Key]++;
        return whole;
    }
}
