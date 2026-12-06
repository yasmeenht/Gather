namespace MasterpieceMVC.Services.Ai;

public sealed class RuleRanker : IOptionRanker
{
    public Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var picks = request.Shortlist.Take(AiResponseValidator.MaxPicks).Select((candidate, index) =>
            new AiPick(index + 1, candidate.RuleScore.Parts, candidate.RuleScore.Score, candidate.RuleScore.Reasons))
            .ToList();
        return Task.FromResult(new OptionRankingResult(new AiRanking(request.Maxima,
            new Dictionary<string, string>(), picks), "rules"));
    }
}
