using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Services.Ai;

public sealed record RankedCandidate(Candidate Candidate, ScoreResult RuleScore);

public sealed record OptionRankingRequest(
    GroupContext Group,
    IReadOnlyDictionary<string, int> Maxima,
    IReadOnlyList<RankedCandidate> Candidates);

public sealed record OptionRankingResult(AiRanking Ranking, string RankedBy, string? Note = null);

public interface IOptionRanker
{
    Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default);
}
