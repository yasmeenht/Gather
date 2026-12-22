using System.Text.Json;
using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Services.Ai;

public static class WishLabels
{
    public static IReadOnlyDictionary<string, string>? Parse(string? text) => Parse(text, out _);

    // Fill a missing label only when every clause is a recognized, non-conflicting phrase.
    // Unknown wording, negations and model failures retain the existing validation/fallback path.
    internal static IReadOnlyDictionary<string, string> CompleteSimpleWish(string wish, IReadOnlyDictionary<string, string> labels)
    {
        var clauses = System.Text.RegularExpressions.Regex.Split(wish.Trim().TrimEnd('.', '!', '؟', '،'),
            @"\s+and\s+|[،,]\s*|\s+و\s*",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        if (clauses.Length < 2) return labels;
        var explicitParts = new Dictionary<string, string>();
        foreach (var clause in clauses)
        {
            var part = clause.Trim().ToLowerInvariant() switch
            {
                "somewhere quiet" or "a quiet place" or "بدي قعدة هادية" or "قعدة هادية" => "setting",
                "not too expensive" or "a modest price" or "بسعر معقول" or "سعر معقول" => "budget",
                _ => null
            };
            if (part is null || !explicitParts.TryAdd(part, "medium")) return labels;
        }
        var complete = labels.ToDictionary();
        foreach (var part in explicitParts) complete.TryAdd(part.Key, part.Value);
        return complete;
    }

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
