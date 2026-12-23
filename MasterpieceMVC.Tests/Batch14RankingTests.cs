using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace MasterpieceMVC.Tests;

public class Batch14RankingTests(ITestOutputHelper output)
{
    internal static OptionRankingRequest Synthetic()
    {
        var day = PlanningScenario.Day;
        var facts = new GroupFacts(day, day, "Amman", 20,
            [[new(day, 10, 17)], [new(day, 11, 16)]],
            [new(20, ["Quiet"], ["Outdoor"], Wish: "Outdoor seating is important"), new(30, ["Games"], ["Indoor"])]);
        var group = new GroupContext(1, "restaurant", null, 2, 120, facts, ["Vegan"], []);
        var options = new[] { 10m, 15m, 20m }.Select((price, i) =>
        {
            var data = new CandidateFacts("Amman", price, day, new(12, 0), 120, true, ["Vegan", "Quiet"]);
            var candidate = new Candidate(i + 1, null, null, $"Sample venue {i + 1}", null, data, "Restaurant", null);
            return new RankedCandidate(candidate, RuleScorer.Score(facts, data));
        }).ToList();
        return new(group, RoomMaxima.Defaults, options);
    }

    [LiveAiFact]
    public async Task LiveRankingBackup()
    {
        var models = (Environment.GetEnvironmentVariable("GATHER_GROQ_MODELS") ?? "").Split(',');
        Assert.Equal(2, models.Length);
        var handler = new Batch12ReliabilityTests.FailPrimary(models[1]);
        using var http = new HttpClient(handler);
        var rules = new RuleRanker();
        var config = new AiOptions
        {
            Enabled = true, Groq = new() { ApiKey = Environment.GetEnvironmentVariable("GATHER_GROQ_KEY"), Models = models }
        };
        var ranker = new AiRanker(new AiChatClient(http), Options.Create(config), rules, new FakeAiRanker(rules));
        var result = await ranker.RankAsync(Synthetic());
        output.WriteLine($"ranking-check calls={handler.Calls} source={result.RankedBy} picks={result.Ranking.Picks.Count} " +
            $"timeout={result.Note?.Contains("timeout")} limited={result.Note?.Contains("429")}");
        Assert.Equal(2, handler.Calls);
        Assert.Equal("groq", result.RankedBy);
        Assert.True(result.Note?.Contains("backup model"));
        Assert.Equal([1, 2, 3], result.Ranking.Picks.Select(p => p.CandidateId).Order());
        Assert.All(result.Ranking.Picks, p => Assert.Equal(p.Parts.Values.Sum(), p.Total));
    }
}
