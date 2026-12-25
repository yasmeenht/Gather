using System.Text.Json;
using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Services.Ai;

/// <summary>
/// The saved priority of a member (preferences.wish_focus), for example {"budget":"high"}.
/// Older rows can also hold "medium" and "dont_care".
/// </summary>
public static class WishLabels
{
    public static string? Save(IEnumerable<string> priorities)
    {
        var chosen = priorities.Where(WishCatalogue.IsPriority).Distinct().Order().ToDictionary(key => key, _ => "high");
        return chosen.Count == 0 ? null : JsonSerializer.Serialize(chosen);
    }

    /// <summary>The categories that matter to the member.</summary>
    public static List<string> Priorities(string? saved) => (Parse(saved) ?? new Dictionary<string, string>())
        .Where(label => label.Value is "high" or "medium" && WishCatalogue.IsPriority(label.Key)).Select(label => label.Key).ToList();

    public static IReadOnlyDictionary<string, string>? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            var labels = new Dictionary<string, string>();
            foreach (var part in document.RootElement.EnumerateObject())
            {
                if (!RoomMaxima.Defaults.ContainsKey(part.Name) || part.Value.ValueKind != JsonValueKind.String)
                    return null;
                var label = part.Value.GetString();
                if (label is not ("high" or "medium" or "dont_care") || !labels.TryAdd(part.Name, label))
                    return null;
            }
            return labels;
        }
        catch (JsonException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (System.Text.EncoderFallbackException) { return null; }
    }
}
