using System.Text.Json;
using System.Text.RegularExpressions;

namespace MasterpieceMVC.Services.Ai;

// Points earned, including base points, are calculated by C#.
public sealed record AiPick(int CandidateId, IReadOnlyDictionary<string, int> Parts, int Total, IReadOnlyList<string> Reasons);

public sealed record AiRanking(IReadOnlyDictionary<string, int> Maxima, IReadOnlyList<AiPick> Picks);

public static class AiResponseValidator
{
    public static readonly string[] Parts = ["dates", "hours", "budget", "city", "interests", "setting"];
    public const int Sum = 95, Lowest = 5, Highest = 35, MaxMove = 5, MaxPicks = 3, MaxReason = 140;

    // The provider supplies only group-wide maximums. Reject duplicate keys and any extra fields.
    internal static IReadOnlyDictionary<string, int>? ReadMaxima(string? text, IReadOnlyDictionary<string, int> baseline)
    {
        try
        {
            using var json = JsonDocument.Parse(text ?? "");
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 1 ||
                !root.TryGetProperty("maxima", out var values) || values.ValueKind != JsonValueKind.Object)
                return null;

            var maxima = new Dictionary<string, int>();
            foreach (var property in values.EnumerateObject())
            {
                if (!baseline.TryGetValue(property.Name, out var original) ||
                    property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetInt32(out var value) ||
                    value is < Lowest or > Highest || Math.Abs(value - original) > MaxMove ||
                    !maxima.TryAdd(property.Name, value))
                    return null;
            }

            return maxima.Count == Parts.Length && maxima.Values.Sum() == Sum ? maxima : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or System.Text.EncoderFallbackException)
        {
            return null;
        }
    }

    // Text members can see must not echo private or redacted details (G-08): emails, phone numbers,
    // links, ids, or our own "[redacted]" marker.
    private static readonly Regex Unsafe = new(
        @"\[redacted\]|[\w.%+\-]+@[\w.\-]+\.[\p{L}]{2,}|\+?\d[\d ()-]{6,}\d|https?://|www\.|\b(?:user|member|partner)\s*id\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>True when text holds an address, phone number, link, account id or the redaction marker.</summary>
    public static bool HasPrivateDetails(string text) => Unsafe.IsMatch(text);

    public static bool IsSafeText(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Trim().Length <= MaxReason && !Unsafe.IsMatch(text);

}
