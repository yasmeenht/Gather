using System.Text.Json;
using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Services.Ai;

public static class WishLabels
{
    public static IReadOnlyDictionary<string, string>? Parse(string? text) => Parse(text, out _);

    internal static IReadOnlyDictionary<string, string>? Parse(string? text, out bool malformed)
    {
        malformed = false;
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
        catch (JsonException) { malformed = true; return null; }
        catch (InvalidOperationException) { return null; }
        catch (System.Text.EncoderFallbackException) { return null; }
    }
}
