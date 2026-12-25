using System.Net;
using System.Net.Http.Json;
using MasterpieceMVC.Services.Ai;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace MasterpieceMVC.Tests;

public class AiReliabilityTests(ITestOutputHelper output)
{
    [Fact]
    public void FailuresAndOmissionsCannotInflateAccuracy()
    {
        var scores = new WishMetrics();
        var empty = new Dictionary<string, string>();
        var high = new Dictionary<string, string> { ["budget"] = "high" };
        scores.Add(empty, null);
        scores.Add(high, null);
        scores.Add(empty, empty);
        scores.Add(high, empty);
        scores.Add(high, new Dictionary<string, string> { ["budget"] = "medium" });
        scores.Add(high, high);
        Assert.Equal((6, 4, 2, 2), (scores.Total, scores.Valid, scores.Empty, scores.Exact));
        Assert.Equal((4, 2, 1), (scores.Expected, scores.Predicted, scores.Correct));
    }

    private static WishReader Reader(HttpClient http, int attempt = 1, int total = 5) =>
        new(new AiChatClient(http), Options.Create(new AiOptions
        {
            Enabled = true, AttemptSeconds = attempt, TotalSeconds = total,
            Groq = new() { ApiKey = "synthetic", Endpoint = "https://example.test/",
                Models = ["main", " MAIN ", "", "backup", "unused"] }
        }));

    private static HttpResponseMessage Reply(string text) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new { choices = new[] { new { message = new { content = text } } } })
    };

    private sealed class Simulated(string failure) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            if (Calls > 1 && failure != "both") return Reply("""{"want":["Outdoor"],"avoid":[],"matters":["budget"]}""");
            switch (failure)
            {
                case "timeout": await Task.Delay(Timeout.Infinite, token); break;
                case "network": throw new HttpRequestException("private text must never be recorded");
                case "invalid": return Reply("not JSON");
                case "labels": return Reply("""{"want":"Outdoor"}""");
                case "empty": return Reply("""{"want":[],"avoid":[],"matters":[]}""");
                case "blank": return Reply("");
                case "envelope": return new(HttpStatusCode.OK) { Content = new StringContent("broken") };
            }
            return new(HttpStatusCode.TooManyRequests);
        }
    }

    [Theory]
    [InlineData("timeout", "Timeout")]
    [InlineData("network", "Network")]
    [InlineData("invalid", "InvalidJson")]
    [InlineData("labels", "InvalidShape")]
    [InlineData("blank", "EmptyReply")]
    [InlineData("envelope", "InvalidEnvelope")]
    [InlineData("limited", "RateLimited")]
    public async Task BackupRecoversOnce(string failure, string category)
    {
        var handler = new Simulated(failure);
        using var http = new HttpClient(handler);
        var result = await Reader(http).ReadDetailedAsync("private text", "restaurant", default);
        Assert.Equal(2, handler.Calls);
        Assert.Equal(category, result.Attempts[0].Outcome.ToString());
        Assert.DoesNotContain("private", result.Attempts[0].ToString());
        Assert.True(result.Attempts[1].Backup);
        Assert.Equal(["budget"], result.Reading!.Matters);
    }

    [Fact]
    public async Task ExhaustionReturnsNoAnswerAndValidEmptyStopsImmediately()
    {
        using var failed = new HttpClient(new Simulated("both"));
        var result = await Reader(failed).ReadDetailedAsync("test", "restaurant", default);
        Assert.Null(result.Reading);
        Assert.Equal(2, result.Attempts.Count);
        Assert.All(result.Attempts, a => Assert.Equal(429, a.HttpStatus));
        using var valid = new HttpClient(new Simulated("empty"));
        var empty = await Reader(valid).ReadDetailedAsync("anything", "restaurant", default);
        Assert.True(empty.Reading!.IsEmpty);
        Assert.Equal(WishOutcome.ValidEmpty, Assert.Single(empty.Attempts).Outcome);
    }

    [Fact]
    public async Task OverallDeadlineAndCallerCancellationPreventBackup()
    {
        var handler = new Simulated("timeout");
        using var http = new HttpClient(handler);
        var reader = Reader(http, attempt: 5, total: 1);
        var result = await reader.ReadDetailedAsync("test", "restaurant", default);
        Assert.Equal(WishOutcome.TotalTimeout, Assert.Single(result.Attempts).Outcome);
        using var caller = new CancellationTokenSource();
        caller.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.ReadAsync("test", "restaurant", caller.Token));
        Assert.Equal(1, handler.Calls);
    }

    // The first response is local. Only the designated backup may receive one synthetic request.
    internal sealed class FailPrimary(string backup) : DelegatingHandler(new HttpClientHandler { AllowAutoRedirect = false })
    {
        public int Calls { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            if (Calls == 1) return new(HttpStatusCode.ServiceUnavailable);
            var json = await request.Content!.ReadFromJsonAsync<System.Text.Json.JsonElement>(token);
            if (Calls != 2 || json.GetProperty("model").GetString() != backup ||
                request.RequestUri?.AbsoluteUri != "https://api.groq.com/openai/v1/chat/completions")
                throw new InvalidOperationException("Unexpected live request.");
            return await base.SendAsync(request, token);
        }
    }

    [LiveAiFact]
    public async Task ControlledLiveBackup()
    {
        var models = new[] { "openai/gpt-oss-120b", "qwen/qwen3.8-27b" };
        var handler = new FailPrimary(models[1]);
        using var http = new HttpClient(handler);
        var reader = new WishReader(new AiChatClient(http), Options.Create(new AiOptions
        {
            Enabled = true, Groq = new() { ApiKey = Environment.GetEnvironmentVariable("GATHER_GROQ_KEY"), Models = models }
        }));
        var result = await reader.ReadDetailedAsync("Only outdoor seating please", "restaurant", default);
        foreach (var attempt in result.Attempts) output.WriteLine($"backup-check {attempt}");
        Assert.Equal(2, handler.Calls);
        Assert.Equal(503, result.Attempts[0].HttpStatus);
        Assert.True(result.Attempts[1].Backup);
        Assert.Contains(result.Reading!.Want, trait => trait.Name == "Outdoor");
    }
}
