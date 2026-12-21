using System.Text.Json;
using MasterpieceMVC.Services.Ai;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace MasterpieceMVC.Tests;

/// <summary>X10: "How do you know your AI works?" 20 labelled wishes, an offline check and an optional live score.</summary>
public class WishAccuracyTests(ITestOutputHelper output)
{
    public sealed record LabelledWish(int Id, string Kind, string Wish, Dictionary<string, string> Expected, string SampleReply);
    private sealed record WishFile(string About, List<LabelledWish> Wishes);

    public static IReadOnlyList<LabelledWish> Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "wishes.json");
        return JsonSerializer.Deserialize<WishFile>(File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Wishes;
    }

    [Fact]
    public void TheSetCoversEveryKindAndOnlyValidLabels()
    {
        var wishes = Load();
        Assert.Equal(20, wishes.Count);
        Assert.Equal(["arabic", "english", "indifference", "injection", "mixed", "slang"], wishes.Select(w => w.Kind).Distinct().Order());
        Assert.All(wishes, w => Assert.NotNull(WishLabels.Parse(JsonSerializer.Serialize(w.Expected))));
    }

    /// <summary>Offline: every sample reply parses to exactly the expected labels.</summary>
    [Fact]
    public void SampleRepliesParseToTheExpectedLabels()
    {
        foreach (var wish in Load())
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
    /// Prints accuracy per part: a part counts as right when the model gives the expected label, or omits it when none is expected.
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
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var reader = new WishReader(new AiChatClient(http), options);
        var right = AiResponseValidator.Parts.ToDictionary(p => p, _ => 0);
        var wishes = Load();
        var failed = 0;
        foreach (var wish in wishes)
        {
            var labels = await reader.ReadAsync(wish.Wish, default);
            if (labels is null) failed++;
            foreach (var part in AiResponseValidator.Parts)
            {
                var expected = wish.Expected.GetValueOrDefault(part);
                var actual = labels?.GetValueOrDefault(part);
                if (expected == actual) right[part]++;
            }
        }
        foreach (var part in AiResponseValidator.Parts)
            output.WriteLine($"{part,-10} {100.0 * right[part] / wishes.Count,5:0.0}%");
        output.WriteLine($"no usable reply: {failed} of {wishes.Count}");
        Assert.True(failed < wishes.Count, "The model never answered. Check the key and model names.");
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
