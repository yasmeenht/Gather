namespace MasterpieceMVC.Services.Matching;

/// <summary>One option of the top 3 with its points.</summary>
public sealed record RankedOption(Candidate Candidate, ScoreResult Score);

/// <summary>The top 3 of every eligible option, and what the group's fairness looks like on them.</summary>
public sealed record RankingResult(int Version, IReadOnlyDictionary<string, int> Maxima, IReadOnlyList<RankedOption> Picks,
    IReadOnlyList<(int Average, int Lowest)> Fairness, bool SomeoneAlwaysCompromises);

/// <summary>Scores every option and keeps the best three. The same facts always give the same order.</summary>
public static class OptionRanking
{
    public const int Keep = 3;

    public static RankingResult Rank(GroupFacts group, IEnumerable<Candidate> options, int version = 2)
    {
        var maxima = version == 1
            ? RoomMaxima.Calculate(group.Members.Select(member => member.Focus).OfType<IReadOnlyDictionary<string, string>>())
            : GroupScorer.Weights;
        var picks = options
            .Select(option => new RankedOption(option, version == 1
                ? RuleScorer.Score(group, option.Facts, maxima) : GroupScorer.Score(group, option.Facts)))
            .OrderByDescending(option => Math.Round(option.Score.Exact ?? option.Score.Score, 6))
            .ThenBy(option => option.Candidate.Facts.Date ?? DateOnly.MaxValue)
            .ThenBy(option => option.Candidate.Facts.Start ?? TimeOnly.MaxValue)
            .ThenBy(option => option.Candidate.Title, StringComparer.OrdinalIgnoreCase)
            .Take(Keep).ToList();

        var facts = picks.Select(pick => pick.Candidate.Facts).ToList();
        var (fairness, always) = version == 1 ? FairnessCalculator.Measure(group, facts)
            : FairnessCalculator.Summary(facts.Select(option => GroupScorer.Members(group, option)
                .Select(member => (int)Math.Round(100 * member.Value)).ToArray()).ToList());
        return new RankingResult(version, maxima, picks, fairness, always);
    }
}
