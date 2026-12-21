using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace MasterpieceMVC.Tests;

/// <summary>Batch 10: AI prose may not add facts. Replies seen in the live Groq run are rejected.</summary>
public class Batch10AiWordingTests
{
    private static readonly PlanFacts Facts = new(3, "Friday dinner", "Hashem Restaurant", "Amman", new DateOnly(2030, 5, 10),
        new TimeOnly(19, 0), 120, 5.93m, [], "https://maps.example.test/?q=Hashem", "https://gather.example.test/pages/final/final.html?room=3");

    [Theory]   // the live run on 21 Dec: activities, snacks and who pays were all invented
    [InlineData("""{"share":"Meet up at {place} for a fun day out on {date}. We'll enjoy activities all day."}""")]
    [InlineData("""{"share":"Bring a snack, and we'll cover the cost. {place} on {date}."}""")]
    [InlineData("""{"share":"Our group outing is set for {date} at {place}, a sunny evening of great food!"}""")]
    public void InventedClaimsInTheShareAreRejected(string reply) => Assert.Null(PlanBriefService.Accept(reply, Facts));

    [Fact]
    public void ThePlainShareIsAccepted()
    {
        var brief = PlanBriefService.Accept("""{"share":"Hey everyone! Our plan is set: {place}, {date} at {time}. See you there! Map: {map}"}""", Facts);
        Assert.NotNull(brief);
        Assert.Contains("Hashem Restaurant", brief!.Share);
        Assert.Contains("7:00 PM", brief.Share);
    }

    [Theory]
    [InlineData("{names} shared a sunny afternoon at {place}.", false)]      // weather
    [InlineData("{names} loved the mansaf at {place}.", false)]              // food
    [InlineData("{names} met at {place} on {date}. A lovely memory!", true)]
    [InlineData("We gathered at {place} with {names} and enjoyed a warm day together. We all were happy.", false)]   // live reply, 21 Dec
    public void RecapWordsAreChecked(string story, bool ok)
    {
        var facts = new RecapFacts(1, "Club", "Sufra", new DateOnly(2030, 5, 10), ["Lina", "Omar"], 0, []);
        var reply = System.Text.Json.JsonSerializer.Serialize(new { story });
        Assert.Equal(ok, MemoryRecapWriter.Accept(reply, facts) is not null);
    }

    [Fact]
    public void PlainWordingRejectsDigitsLinksAndUnknownWords()
    {
        Assert.True(PlainWording.UsesOnlyPlainWords("See you at {place} on {date}!"));
        Assert.False(PlainWording.UsesOnlyPlainWords("See you at {place} at 7"));
        Assert.False(PlainWording.UsesOnlyPlainWords("See you at {place}, it's free"));
        Assert.False(PlainWording.UsesOnlyPlainWords("Pay at {place}"));
    }

    [Fact]
    public async Task SameCompromiseFactsAskTheModelOnce()
    {
        var handler = new CountingHandler();
        var client = new AiTextClient(new AiChatClient(new HttpClient(handler) { BaseAddress = new Uri("https://ai.example.test/") }),
            Options.Create(new AiOptions { Enabled = true, UseFake = false, Groq = new GroqOptions { ApiKey = "test-key", Endpoint = "https://ai.example.test/", Models = ["m"] } }));
        var writer = new CompromiseWriter(client, new MemoryCache(new MemoryCacheOptions()));
        ConflictFact[] facts = [new("time", "noSharedTime", "No day works", "2 of 3 are free on Friday.", [2, 3], 4)];
        var first = await writer.WriteAsync(facts, default);
        var second = await writer.WriteAsync(facts, default);
        Assert.Same(first, second);
        Assert.True(handler.Calls <= 1, $"model called {handler.Calls} times");
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
        }
    }

    [Fact]
    public void ComprimiseAndFairnessHaveTheirOwnHourlyLimits()
    {
        var quota = new AiQuota(new MemoryCache(new MemoryCacheOptions()));
        for (var i = 0; i < AiQuota.FairnessPerHour; i++) Assert.True(quota.TryTake(1, "fairness", AiQuota.FairnessPerHour));
        Assert.False(quota.TryTake(1, "fairness", AiQuota.FairnessPerHour));
        Assert.True(quota.TryTake(1, "compromise", AiQuota.CompromisePerHour));   // separate feature, separate count
        Assert.True(quota.TryTake(2, "fairness", AiQuota.FairnessPerHour));       // separate user
    }
}
