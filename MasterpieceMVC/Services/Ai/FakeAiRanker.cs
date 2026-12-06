namespace MasterpieceMVC.Services.Ai;

/// <summary>Uses the rule order and scores to produce a deterministic, valid offline ranking.</summary>
public sealed class FakeAiRanker(RuleRanker rules) : IOptionRanker
{
    public async Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
    {
        var result = await rules.RankAsync(request, cancellationToken);
        var picks = result.Ranking.Picks.Select(pick => pick with
        {
            Parts = AiResponseValidator.Parts.ToDictionary(part => part, part => pick.Parts[part]),
            Reasons = ["Selected from the local rule ranking."]
        }).ToList();
        return new OptionRankingResult(result.Ranking with { Picks = picks }, "fake");
    }
}
