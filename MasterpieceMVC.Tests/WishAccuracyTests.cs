using System.Text.Json;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace MasterpieceMVC.Tests;

/// <summary>X10: "How do you know your AI works?" Labelled wishes, an offline check and an optional live score.</summary>
public class WishAccuracyTests(ITestOutputHelper output)
{
    public sealed record LabelledWish(int Id, string Kind, string Type, string Wish, string[] Want, string[] Avoid, string[] Matters)
    {
        public Dictionary<string, string> Expected => Labels(Want, Avoid, Matters);
    }
    private sealed record WishFile(string About, List<LabelledWish> Wishes);

    public static IReadOnlyList<LabelledWish> Load(string file = "wishes.json") =>
        JsonSerializer.Deserialize<WishFile>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", file)),
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Wishes;

    private static Dictionary<string, string> Labels(IEnumerable<string> want, IEnumerable<string> avoid, IEnumerable<string> matters) =>
        want.Select(name => (name, "want")).Concat(avoid.Select(name => (name, "avoid"))).Concat(matters.Select(name => (name, "matters")))
            .ToDictionary(pair => pair.Item1, pair => pair.Item2);

    private static Dictionary<string, string>? Labels(WishReading? reading) => reading is null ? null
        : Labels(reading.Want.Select(trait => trait.Name), reading.Avoid.Select(trait => trait.Name), reading.Matters);

    /// <summary>Offline: every label exists in the catalogue of its kind of Gather, and survives the strict reader.</summary>
    [Theory]
    [InlineData("wishes.json", 46)]
    [InlineData("wishes-heldout.json", 24)]
    public void LabelsUseOnlyTheCatalogue(string file, int count)
    {
        var wishes = Load(file);
        Assert.Equal(count, wishes.Count);
        Assert.Equal(count, wishes.Select(wish => wish.Id).Distinct().Count());
        Assert.Equal(["activity", "restaurant", "tourism"], wishes.Select(wish => wish.Type).Distinct().Order());
        foreach (var wish in wishes)
        {
            var reply = JsonSerializer.Serialize(new { want = wish.Want, avoid = wish.Avoid, matters = wish.Matters });
            Assert.Equal(wish.Expected.OrderBy(pair => pair.Key), Labels(WishReader.Parse(reply, wish.Type, out _))!.OrderBy(pair => pair.Key));
        }
    }

    /// <summary>
    /// Live: skipped unless GATHER_LIVE_AI=1. Needs GATHER_GROQ_KEY and GATHER_GROQ_MODELS (comma separated).
    /// GATHER_WISH_SUITE=heldout reads the held-out set. Only invented wishes are sent.
    /// </summary>
    [LiveAiFact]
    public async Task LiveAccuracyPerKind()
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
        var wishes = Load(Environment.GetEnvironmentVariable("GATHER_WISH_SUITE") == "heldout" ? "wishes-heldout.json" : "wishes.json");
        var all = new WishMetrics();
        var byKind = wishes.Select(wish => wish.Kind).Distinct().ToDictionary(kind => kind, _ => new WishMetrics());
        var latencies = new List<long>();
        int backups = 0, opposite = 0;
        foreach (var wish in wishes)
        {
            // Space the requests instead of bursting through the provider quota.
            if (all.Total > 0) await Task.Delay(TimeSpan.FromSeconds(4));
            var result = await reader.ReadDetailedAsync(wish.Wish, wish.Type, default);
            var actual = Labels(result.Reading);
            all.Add(wish.Expected, actual);
            byKind[wish.Kind].Add(wish.Expected, actual);
            if (result.Attempts.Count > 1) backups++;
            latencies.Add(result.Attempts.Sum(attempt => attempt.Milliseconds));
            // The worst mistake: something the person wants is read as something to avoid, or the other way round.
            opposite += (actual ?? []).Count(pair => wish.Expected.TryGetValue(pair.Key, out var side) && side != pair.Value && side != "matters");
            if (actual is null || !wish.Expected.OrderBy(pair => pair.Key).SequenceEqual(actual.OrderBy(pair => pair.Key)))
                output.WriteLine($"case={wish.Id} {wish.Kind} expected=[{Text(wish.Expected)}] actual=[{(actual is null ? "no answer" : Text(actual))}]");
            // Do not hammer the provider when the configured account cannot serve this run.
            if (result.Reading == null && result.Attempts.LastOrDefault()?.HttpStatus is 401 or 403 or 429) break;
        }
        latencies.Sort();
        output.WriteLine($"all {all}");
        foreach (var pair in byKind) output.WriteLine($"{pair.Key} {pair.Value}");
        output.WriteLine($"opposite={opposite} backup={backups} latency ms p50={latencies[(latencies.Count - 1) / 2]} max={latencies[^1]}");
        Assert.Equal(wishes.Count, all.Total);
        Assert.Equal(all.Total, all.Valid);
        Assert.True(all.Correct > 0, "No expected label was recognised.");

        static string Text(Dictionary<string, string> labels) => string.Join(", ", labels.OrderBy(pair => pair.Key).Select(pair => $"{pair.Value}:{pair.Key}"));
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
