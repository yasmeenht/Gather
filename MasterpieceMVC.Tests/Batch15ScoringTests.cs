using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class Batch15ScoringTests
{
    [Fact]
    public void AFormerNinthPlaceOptionWinsAfterTheSameWeightChangeForEveryone()
    {
        var day = Day;
        var group = new GroupFacts(day, day, "Amman", 20,
            [[new(day, 10, 14)], [new(day, 11, 15)]],
            [new(20, ["Quiet"], ["Outdoor"]), new(30, ["Quiet"], ["Outdoor"])]);
        Candidate Option(int id, string name, decimal price, bool outdoor, string interest) =>
            new(id, null, null, name, null, new("Amman", price, day, new(12, 0), 120, outdoor, [interest]), "Restaurant", null);
        var contenders = Enumerable.Range(1, 8).Reverse()
            .Select(i => Option(i, $"Indoor {i}", 20, false, "Quiet"))
            .Append(Option(9, "Outdoor", 15, true, "Games"))
            .Select(c => new RankedCandidate(c, RuleScorer.Score(group, c.Facts))).ToArray();
        var request = new OptionRankingRequest(new(1, "restaurant", null, 2, 120, group, [], []),
            RoomMaxima.Defaults, contenders);

        // Both options earn 60 common points. Indoor earns 6+15+0; outdoor earns 8+0+10.
        Assert.All(contenders[..8], option => Assert.Equal(81, option.RuleScore.Score));
        Assert.Equal(78, contenders[8].RuleScore.Score);
        var original = RuleRanker.Calculate(request, request.Maxima, "rules");
        Assert.Equal([8, 7, 6], original.Ranking.Picks.Select(p => p.CandidateId));

        // Shift 5 from interests to setting. Indoor earns 6+10+0; outdoor earns 8+0+15.
        var maxima = request.Maxima.ToDictionary();
        maxima["setting"] = 15;
        maxima["interests"] = 10;
        var adjusted = RuleRanker.Calculate(request, maxima, "groq");
        Assert.Equal([9, 8, 7], adjusted.Ranking.Picks.Select(p => p.CandidateId));
        Assert.Equal([83, 76, 76], adjusted.Ranking.Picks.Select(p => p.Total));
        Assert.All(adjusted.Ranking.Picks, pick => Assert.Equal(pick.Total, pick.Parts.Values.Sum()));
    }

    [Fact]
    public void ConflictingWishesSplitInfluence()
    {
        var weights = RoomMaxima.Calculate([
            new Dictionary<string, string> { ["interests"] = "high" },
            new Dictionary<string, string> { ["setting"] = "high" }
        ]);
        // Raw weights 20,20,15,15,25,20 scaled by 95/115, then rounded with the remainder going to interests.
        Assert.Equal([17, 17, 12, 12, 20, 17], RoomMaxima.Defaults.Keys.Select(key => weights[key]));
    }

    [Fact]
    public async Task GenerationEvaluatesAllNineEligibleOptionsAndSavesOnlyThree()
    {
        var ranker = new CountCandidates();
        using var s = new PlanningScenario(places: 9, ranker: ranker);
        await s.SubmitAsync(Manager, Member, Third);
        var result = await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true));
        Assert.Null(result.Fail);
        Assert.Equal(9, ranker.Count);
        Assert.Equal(3, result.Payload!.Items.Count);
        Assert.All(result.Payload.Items, item => Assert.Equal(item.Match,
            item.Explain!.BasePoints + item.Explain.Parts.Sum(part => part.Final)));
    }

    private sealed class CountCandidates : IOptionRanker
    {
        public int Count { get; private set; }

        public Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
        {
            Count = request.Candidates.Count;
            return new RuleRanker().RankAsync(request, cancellationToken);
        }
    }
}
