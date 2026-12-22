using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MasterpieceMVC.Services.Matching;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services.Ai;

/// <summary>One compromise option shown to the manager. Adds = places it would bring back (C# count).</summary>
public sealed record CompromiseOption(string FactId, string Title, string Text, int? Adds);

/// <summary>GET /api/ai/rooms/{id}/compromise. Source is "ai", "template" or "none" (the group is not stuck).</summary>
public sealed record CompromiseDto(IReadOnlyList<CompromiseOption> Options, string Source);

/// <summary>
/// C09: the AI only orders the facts ConflictFinder found, most helpful first. Titles and texts are always C#'s
/// own (Batch 10: free AI wording could suggest places, prices or changes no fact supports). The same facts are
/// answered from a 30-minute cache, so reopening the panel does not call the model again.
/// </summary>
public sealed class CompromiseWriter(AiTextClient ai, IMemoryCache? cache = null)
{
    public const int MaxOptions = 3, TitleLimit = 60, TextLimit = 200;

    private const string Instructions = """
        A planning group is stuck. Turn the supplied facts into at most three short, neutral options for the
        group's manager. Return only a JSON object: {"options":[{"factId":"time","title":"...","text":"..."}]}
        Use only the supplied factIds, each at most once, most helpful first. Title at most 60 characters, text
        at most 200. Use only numbers that appear in that fact. Never blame or name anyone, never invent
        places, prices or dates, and never suggest changing another person's answers.
        """;

    public async Task<CompromiseDto> WriteAsync(IReadOnlyList<ConflictFact> facts, CancellationToken token)
    {
        if (facts.Count == 0) return new CompromiseDto([], "none");
        var prompt = JsonSerializer.Serialize(facts.Select(f => new { factId = f.Id, type = f.Type, numbers = f.Numbers, adds = f.Adds, summary = f.Text }));
        var key = "Gather.Compromise." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(prompt)));
        if (cache is not null && cache.TryGetValue<CompromiseDto>(key, out var cached) && cached is not null) return cached;
        var result = await ai.AskAsync(Instructions, prompt, reply => Accept(reply, facts), token, AiFeature.Compromise) is { } options
            ? new CompromiseDto(options, "ai")
            : new CompromiseDto(Template(facts), "template");
        return cache is null ? result : cache.Set(key, result, TimeSpan.FromMinutes(30));
    }

    public static IReadOnlyList<CompromiseOption> Template(IReadOnlyList<ConflictFact> facts) =>
        facts.Take(MaxOptions).Select(f => new CompromiseOption(f.Id, f.Title, f.Text, f.Adds)).ToList();

    /// <summary>
    /// Null unless every option names a real fact, once, with safe text and only that fact's numbers.
    /// The reply decides the order only; each option shows the fact's own title and text.
    /// </summary>
    public static IReadOnlyList<CompromiseOption>? Accept(string reply, IReadOnlyList<ConflictFact> facts)
    {
        using var document = JsonDocument.Parse(reply);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("options", out var list) || list.ValueKind != JsonValueKind.Array)
            return null;
        var byId = facts.ToDictionary(f => f.Id);
        var seen = new HashSet<string>();
        var options = new List<CompromiseOption>();
        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) return null;
            var id = Read(item, "factId");
            var title = Read(item, "title");
            var text = Read(item, "text");
            if (id is null || title is null || text is null || !byId.TryGetValue(id, out var fact) || !seen.Add(id)) return null;
            if (title.Length > TitleLimit || text.Length > TextLimit) return null;
            if (!AiResponseValidator.IsSafeText(title) || AiResponseValidator.HasPrivateDetails(text))
                return null;
            var allowed = fact.Numbers.Append(fact.Adds ?? -1).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToHashSet();
            if (System.Text.RegularExpressions.Regex.Matches(title + " " + text, @"\d+").Any(m => !allowed.Contains(m.Value))) return null;
            options.Add(new CompromiseOption(id, fact.Title, fact.Text, fact.Adds));
        }
        return options.Count is >= 1 and <= MaxOptions ? options : null;
    }

    private static string? Read(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString()!.Trim() is { Length: > 0 } text
            ? text : null;

}
