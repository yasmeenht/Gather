namespace MasterpieceMVC.Services.Ai;

/// <summary>Uses the rule order and scores to produce a deterministic, valid offline ranking.</summary>
public sealed class FakeAiRanker(RuleRanker rules) : IOptionRanker
{
    public async Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
    {
        var result = await rules.RankAsync(request, cancellationToken);
        return result with { RankedBy = "fake", Note = "Offline demo: no AI was called." };
    }
}
