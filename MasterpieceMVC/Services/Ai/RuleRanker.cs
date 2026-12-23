using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Services.Ai;

public sealed class RuleRanker : IOptionRanker
{
    public Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Calculate(request, request.Maxima, "rules"));
    }

    internal static OptionRankingResult Calculate(OptionRankingRequest request,
        IReadOnlyDictionary<string, int> maxima, string source, string? note = null)
    {
        var picks = request.Candidates.Select((entry, index) => new
            {
                entry.Candidate,
                Id = index + 1,
                Final = ReferenceEquals(maxima, request.Maxima)
                    ? entry.RuleScore
                    : RuleScorer.Score(request.Group.Facts, entry.Candidate.Facts, maxima)
            })
            .OrderByDescending(option => option.Final.Score)
            .ThenBy(option => option.Candidate.Facts.Date ?? DateOnly.MaxValue)
            .ThenBy(option => option.Candidate.Facts.Start ?? TimeOnly.MaxValue)
            .ThenBy(option => option.Candidate.Title, StringComparer.OrdinalIgnoreCase)
            .Take(AiResponseValidator.MaxPicks)
            .Select(option => new AiPick(option.Id, option.Final.Parts, option.Final.Score, option.Final.Reasons))
            .ToList();
        return new OptionRankingResult(new AiRanking(maxima, picks), source, note);
    }
}
