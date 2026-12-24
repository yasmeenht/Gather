using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class ScoringAndAiHealthTests
{
    [Fact]
    public void IndependentTwoMemberScoreAndFairness()
    {
        var request = LiveRankingBackupTests.Synthetic();
        // Half the members match interests and setting. Base + dates + hours + city + interests + setting = 73.
        // At 10, 15 and 20 JD the tightest budget earns 10.5, 8.25 and 6 points.
        Assert.Equal([84, 81, 79], request.Candidates.Select(o => o.RuleScore.Score));
        var group = request.Group.Facts;
        var options = request.Candidates.Select(x => x.Candidate.Facts).ToArray();
        var fit = FairnessCalculator.Measure(group, options);
        Assert.All(fit.Options, item => Assert.Equal((75, 50), item));
        Assert.False(fit.SomeoneAlwaysCompromises);
        var maxima = RoomMaxima.Calculate([new Dictionary<string, string> { ["budget"] = "high" }]);
        Assert.Equal([18, 18, 22, 14, 14, 9], new[] { "dates", "hours", "budget", "city", "interests", "setting" }.Select(k => maxima[k]));
        Assert.Equal(95, maxima.Values.Sum());
        Assert.Equal(0, RuleScorer.Score(group, options[0] with { PricePerPerson = 30 }).Parts["budget"]);
    }

    [Fact]
    public async Task TourismRegionRequiresKnownMatchingCityAndFullVisit()
    {
        using var s = new PlanningScenario();
        var places = s.Db.Places.OrderBy(p => p.Id).ToList();
        places[0].City = new City { Name = "Irbid", Region = "north" };
        places[1].City = new City { Name = "Aqaba", Region = "south" };
        s.Db.Rooms.Single().Region = "north";
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        await s.SubmitAsync(Manager, Member, Third);
        var result = await new CandidateService(s.Db).FindAsync(s.Room.Id);
        var only = Assert.Single(result!.Candidates);
        Assert.Equal("Irbid", only.Facts.City);
        Assert.Equal(480, only.Facts.DurationMinutes);
    }

    [Fact]
    public async Task RecapRefreshesNamesEvenWhenTheCountIsUnchanged()
    {
        using var s = new PlanningScenario();
        var album = new Album { RoomId = s.Room.Id, Title = "Album" };
        s.Db.Albums.Add(album);
        s.Db.Rooms.Single().Stage = "done";
        await s.Db.Users.Where(u => u.Id == Member).ExecuteUpdateAsync(set => set.SetProperty(u => u.FullName, "Before Change"));
        await s.Db.SaveChangesAsync();
        using var http = new HttpClient();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var writer = new MemoryRecapWriter(s.Db, new AiTextClient(new AiChatClient(http), Options.Create(new AiOptions())), cache);
        Assert.Contains("Before", (await writer.RecapAsync(album.Id, Manager))!.Story);
        await s.Db.Users.Where(u => u.Id == Member).ExecuteUpdateAsync(set => set.SetProperty(u => u.FullName, "After Change"));
        await s.Db.SaveChangesAsync();
        Assert.Contains("After", (await writer.RecapAsync(album.Id, Manager))!.Story);
    }

    private sealed class Limited : HttpMessageHandler
    {
        private int calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(++calls % 2 == 1 ? new HttpResponseMessage(HttpStatusCode.TooManyRequests) :
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { choices = new[] { new { message = new { content = "{}" } } } })
                });
    }

    [Fact]
    public async Task HealthSeparatesInstanceCallsFromSevenDayRankingHistory()
    {
        using var s = new PlanningScenario();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var http = new HttpClient(new Limited());
        var chat = new AiChatClient(http, cache);
        var settings = Options.Create(new AiOptions
        {
            Enabled = true, Groq = new() { Models = ["private-main", "private-backup"], ApiKey = "private-key" }
        });
        var now = DateTime.UtcNow;
        s.Db.Recommendations.Add(new Recommendation { RoomId = s.Room.Id, Title = "Future", Rank = 1, CreatedAt = now.AddDays(1) });
        await s.Db.SaveChangesAsync();
        await new WishReader(chat, settings).ReadAsync("private-wish", default);
        await new AiTextClient(chat, settings).AskAsync("private-prompt", "private-input", x => x, default, AiFeature.PlanBrief);
        var rules = new RuleRanker();
        var result = await new AiRanker(chat, settings, rules, new FakeAiRanker(rules)).RankAsync(LiveRankingBackupTests.Synthetic());
        Assert.Equal("rules", result.RankedBy);
        var health = await new AiHealthService(s.Db, settings, cache).SummaryAsync(now);
        Assert.Equal(0, health.Rankings);
        Assert.Equal(6, health.InstanceAttempts!.Count);
        Assert.Contains(new AiAttemptCount("Wish", true, "EmptyLabels", 1), health.InstanceAttempts);
        Assert.Contains(new AiAttemptCount("PlanBrief", true, "Accepted", 1), health.InstanceAttempts);
        Assert.Contains(new AiAttemptCount("Ranking", false, "RateLimited", 1), health.InstanceAttempts);
        Assert.Contains(new AiAttemptCount("Ranking", true, "Invalid", 1), health.InstanceAttempts);
        Assert.DoesNotContain("private-", JsonSerializer.Serialize(health));
    }
}
