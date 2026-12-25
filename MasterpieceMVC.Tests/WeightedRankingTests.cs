using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class WeightedRankingTests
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
            .ToArray();

        // Both options earn 60 common points. Indoor earns 6+15+0; outdoor earns 8+0+10.
        Assert.All(contenders[..8], option => Assert.Equal(81, RuleScorer.Score(group, option.Facts).Score));
        Assert.Equal(78, RuleScorer.Score(group, contenders[8].Facts).Score);
        Assert.Equal([1, 2, 3], OptionRanking.Rank(group, contenders, 1).Picks.Select(p => p.Candidate.PartnerId!.Value));   // equal scores: by name

        // Everyone calls the setting important. Version 1 then moves points for the whole group.
        var focused = group with { Members = group.Members.Select(m => m with { Focus = new Dictionary<string, string> { ["setting"] = "high" } }).ToList() };
        var adjusted = OptionRanking.Rank(focused, contenders, 1);
        Assert.Equal(9, adjusted.Picks[0].Candidate.PartnerId);
        Assert.All(adjusted.Picks, pick => Assert.Equal(pick.Score.Score, pick.Score.Parts.Values.Sum()));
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

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task GenerationSavesOnlyThreeOfNineEligibleOptions(int scoring)
    {
        using var s = new PlanningScenario(places: 9, scoring: scoring);
        await s.SubmitAsync(Manager, Member, Third);
        var result = await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true));
        Assert.Null(result.Fail);
        Assert.Equal(3, result.Payload!.Items.Count);
        Assert.All(result.Payload.Items, item => Assert.Equal((null, scoring), (item.Match, item.ScoringVersion)));
    }
}
