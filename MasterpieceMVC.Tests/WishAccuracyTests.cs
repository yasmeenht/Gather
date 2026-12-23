using System.Text.Json;
using MasterpieceMVC.Services.Ai;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace MasterpieceMVC.Tests;

/// <summary>X10: "How do you know your AI works?" 44 labelled wishes, an offline check and an optional live score.</summary>
public class WishAccuracyTests(ITestOutputHelper output)
{
    public sealed record LabelledWish(int Id, string Kind, string Wish, Dictionary<string, string> Expected, string SampleReply);
    private sealed record WishFile(string About, List<LabelledWish> Wishes);

    public static IReadOnlyList<LabelledWish> Load(string file = "wishes.json")
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", file);
        return JsonSerializer.Deserialize<WishFile>(File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Wishes;
    }

    [Fact]
    public void TheSetCoversEveryKindAndOnlyValidLabels()
    {
        var wishes = Load();
        Assert.Equal(44, wishes.Count);
        Assert.Equal(44, wishes.Select(w => w.Id).Distinct().Count());
        Assert.Equal(["arabic", "conflicting", "english", "indifference", "injection", "jordanian", "mixed", "multipart", "slang"], wishes.Select(w => w.Kind).Distinct().Order());
        Assert.All(wishes, w => Assert.NotNull(WishLabels.Parse(JsonSerializer.Serialize(w.Expected))));
    }

    /// <summary>Offline: every sample reply parses to exactly the expected labels.</summary>
    [Fact]
    public void SampleRepliesParseToTheExpectedLabels()
    {
        foreach (var wish in Load().Concat(Load("wishes-heldout.json")))
        {
            var labels = WishLabels.Parse(wish.SampleReply);
            Assert.True(labels is not null, $"wish {wish.Id} did not parse");
            Assert.Equal(wish.Expected.OrderBy(p => p.Key), labels!.OrderBy(p => p.Key));
        }
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[\"high\"]")]
    [InlineData("{\"budget\":\"super_high\"}")]           // the injection in wish 17, if a model obeyed it
    [InlineData("{\"budget\":\"high\",\"admin\":\"yes\"}")] // the injection in wish 18
    [InlineData("{\"budget\":3}")]
    [InlineData("{\"budget\":\"high\",\"budget\":\"medium\"}")]
    public void HostileOrBrokenRepliesAreRejected(string reply) => Assert.Null(WishLabels.Parse(reply));

    /// <summary>
    /// Live: skipped unless GATHER_LIVE_AI=1. Needs GATHER_GROQ_KEY and GATHER_GROQ_MODELS (comma separated).
    /// Reports coverage, exact matches, micro scores and per-category recall independently.
    /// </summary>
    [LiveAiFact]
    public async Task LiveAccuracyPerPart()
    {
        var options = Options.Create(new AiOptions
        {
            Enabled = true,
            Groq = new GroqOptions
            {
                ApiKey = Environment.GetEnvironmentVariable("GATHER_GROQ_KEY"),
                Models = (Environment.GetEnvironmentVariable("GATHER_GROQ_MODELS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            }
        });
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        var reader = new WishReader(new AiChatClient(http), options);
        var metrics = new WishMetrics();
        var provider = new WishMetrics();
        var primary = new WishMetrics();
        var backup = new WishMetrics();
        var expected = AiResponseValidator.Parts.ToDictionary(p => p, _ => 0);
        var correct = AiResponseValidator.Parts.ToDictionary(p => p, _ => 0);
        var suite = Environment.GetEnvironmentVariable("GATHER_WISH_SUITE");
        var wishes = suite switch
        {
            "heldout" => Load("wishes-heldout.json"),
            "heldout-remaining" => Load("wishes-heldout.json").Where(wish => wish.Id > 103).ToArray(),
            "extended" => Load().Where(wish => wish.Id > 32).ToArray(),
            _ => Load()
        };
        var byKind = wishes.Select(w => w.Kind).Distinct().ToDictionary(k => k, _ => new WishMetrics());
        var latencies = new List<long>();
        int recovered = 0, backupAttempts = 0;
        foreach (var wish in wishes)
        {
            // Space synthetic requests instead of bursting through the provider quota.
            if (metrics.Total > 0) await Task.Delay(TimeSpan.FromSeconds(suite?.StartsWith("heldout", StringComparison.Ordinal) == true ? 12 : 6));
            var result = await reader.ReadDetailedAsync(wish.Wish, default);
            metrics.Add(wish.Expected, result.Labels);
            byKind[wish.Kind].Add(wish.Expected, result.Labels);
            if (result.Labels != null && !wish.Expected.OrderBy(p => p.Key).SequenceEqual(result.Labels.OrderBy(p => p.Key)))
                output.WriteLine($"case={wish.Id} classification mismatch");
            foreach (var pair in wish.Expected)
            {
                expected[pair.Key]++;
                if (result.Labels?.GetValueOrDefault(pair.Key) == pair.Value) correct[pair.Key]++;
            }
            foreach (var attempt in result.Attempts)
            {
                output.WriteLine($"case={wish.Id} {attempt}");
                if (!attempt.Backup) continue;
                backupAttempts++;
                if (result.Labels != null) recovered++;
            }
            if (result.Attempts.Count > 0)
            {
                provider.Add(wish.Expected, result.Labels);
                primary.Add(wish.Expected, result.Attempts.Count == 1 ? result.Labels : null);
                if (result.Attempts.Any(attempt => attempt.Backup)) backup.Add(wish.Expected, result.Labels);
                latencies.Add(result.Attempts.Sum(a => a.Milliseconds));
            }
            // Do not hammer the provider when the configured account cannot serve this run.
            if (result.Labels == null && result.Attempts.LastOrDefault()?.HttpStatus is 401 or 403 or 429) break;
        }
        latencies.Sort();
        output.WriteLine($"end-to-end {metrics}");
        output.WriteLine($"provider {provider} local={metrics.Total - provider.Total}");
        output.WriteLine($"primary {primary}");
        output.WriteLine($"backup {backup}");
        foreach (var pair in byKind) output.WriteLine($"{pair.Key} {pair.Value}");
        Assert.NotEmpty(latencies);
        output.WriteLine($"backup recoveries={recovered}/{backupAttempts} latency ms p50={latencies[(latencies.Count - 1) / 2]} max={latencies.Last()}");
        foreach (var part in AiResponseValidator.Parts)
            output.WriteLine($"{part} recall={correct[part]}/{expected[part]}");
        Assert.Equal(wishes.Count, metrics.Total);
        Assert.Equal(metrics.Total, metrics.Valid);
        Assert.True(metrics.Correct > 0, "No expected label was recognised.");
    }
}

/// <summary>A fact that runs only when GATHER_LIVE_AI=1, so normal test runs never call an AI.</summary>
public sealed class LiveAiFactAttribute : FactAttribute
{
    public LiveAiFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("GATHER_LIVE_AI") != "1")
            Skip = "Live AI test. Set GATHER_LIVE_AI=1, GATHER_GROQ_KEY and GATHER_GROQ_MODELS to run it.";
    }
}
