using System.Text.Json;

namespace MasterpieceMVC.Services.Ai;

/// <summary>One option the AI picked, after checking. Total is ours: 5 base + the parts.</summary>
public sealed record AiPick(int CandidateId, IReadOnlyDictionary<string, int> Parts, int Total, IReadOnlyList<string> Reasons);

/// <summary>A checked answer: the maximums after the AI's ±5, why each one moved, and the picks in order.</summary>
public sealed record AiRanking(
    IReadOnlyDictionary<string, int> Maxima,
    IReadOnlyDictionary<string, string> MaximaReasons,
    IReadOnlyList<AiPick> Picks);

/// <summary>Either a ranking or the first rule the reply broke. Never both.</summary>
public sealed record AiCheck(AiRanking? Ranking, string? Error)
{
    public bool Ok => Ranking is not null;
    public static AiCheck Fail(string error) => new(null, error);
}

/// <summary>Exercise 10. Text in, a checked ranking or the first failed rule out. Never throws on bad text.</summary>
public static class AiResponseValidator
{
    public static readonly string[] Parts = ["dates", "hours", "budget", "city", "interests", "setting"];
    public const int Base = 5, Sum = 95, Lowest = 5, Highest = 35, MaxMove = 5, MaxPicks = 3, MaxReason = 140;

    public static AiCheck Validate(string? text, IReadOnlyCollection<int> sentIds, IReadOnlyDictionary<string, int> roomMaxima)
    {
        try
        {
            using var document = JsonDocument.Parse(text ?? "");
            return ValidateObject(document.RootElement, sentIds, roomMaxima);
        }
        catch (JsonException)
        {
            return AiCheck.Fail("The reply is not JSON.");
        }
        // Broken text inside valid-looking JSON, e.g. half of an emoji ("\uD800"):
        // reading that name or string throws InvalidOperationException (escaped) or EncoderFallbackException (raw).
        catch (InvalidOperationException)
        {
            return AiCheck.Fail("The reply contains broken text.");
        }
        catch (System.Text.EncoderFallbackException)
        {
            return AiCheck.Fail("The reply contains broken text.");
        }
    }

    private static AiCheck ValidateObject(JsonElement root, IReadOnlyCollection<int> sentIds,
        IReadOnlyDictionary<string, int> roomMaxima)
    {
        if (root.ValueKind != JsonValueKind.Object) return AiCheck.Fail("The reply is not a JSON object.");

        // 2. Maxima: known parts only, whole, within ±5 of the room's, 5–35, a reason for each change, sum 95.
        if (!root.TryGetProperty("maxima", out var maximaJson) || maximaJson.ValueKind != JsonValueKind.Object)
            return AiCheck.Fail("maxima is missing.");
        foreach (var property in maximaJson.EnumerateObject())
            if (!Parts.Contains(property.Name)) return AiCheck.Fail($"Unknown part \"{property.Name}\" in maxima.");

        root.TryGetProperty("maximaReasons", out var whyJson);
        var maxima = new Dictionary<string, int>();
        var why = new Dictionary<string, string>();
        foreach (var part in Parts)
        {
            if (!TryWhole(maximaJson, part, out var max)) return AiCheck.Fail($"Maximum for {part} is missing or not a whole number.");
            if (!roomMaxima.TryGetValue(part, out var room)) return AiCheck.Fail($"Room maximum for {part} is missing.");
            if (Math.Abs((long)max - room) > MaxMove) return AiCheck.Fail($"Maximum for {part} moved more than {MaxMove} ({room} → {max}).");
            if (max < Lowest || max > Highest) return AiCheck.Fail($"Maximum for {part} is outside {Lowest}–{Highest}.");
            if (max != room)
            {
                var reason = Text(whyJson, part);
                if (reason is null) return AiCheck.Fail($"No reason for changing {part}.");
                why[part] = reason;
            }
            maxima[part] = max;
        }
        var sum = maxima.Values.Sum();
        if (sum != Sum) return AiCheck.Fail($"Maxima add up to {sum}, not {Sum}.");

        // 3. Picks: exactly min(3, sent), ids we sent, no repeats.
        if (!root.TryGetProperty("picks", out var picksJson) || picksJson.ValueKind != JsonValueKind.Array)
            return AiCheck.Fail("picks is missing.");
        var expected = Math.Min(MaxPicks, sentIds.Count);
        if (picksJson.GetArrayLength() != expected) return AiCheck.Fail($"Expected {expected} picks, got {picksJson.GetArrayLength()}.");

        var sent = sentIds.ToHashSet();
        var seen = new HashSet<int>();
        var picks = new List<AiPick>();
        foreach (var pick in picksJson.EnumerateArray())
        {
            if (pick.ValueKind != JsonValueKind.Object || !TryWhole(pick, "candidateId", out var id))
                return AiCheck.Fail("A pick has no whole candidateId.");
            if (!sent.Contains(id)) return AiCheck.Fail($"Candidate {id} was not sent.");
            if (!seen.Add(id)) return AiCheck.Fail($"Candidate {id} is picked twice.");

            // 4. Every part present, whole, 0 to its (new) maximum. The total is ours.
            if (!pick.TryGetProperty("parts", out var partsJson) || partsJson.ValueKind != JsonValueKind.Object)
                return AiCheck.Fail($"Candidate {id} has no parts.");
            var parts = new Dictionary<string, int>();
            foreach (var part in Parts)
            {
                if (!TryWhole(partsJson, part, out var value)) return AiCheck.Fail($"Part {part} of candidate {id} is missing or not a whole number.");
                if (value < 0 || value > maxima[part]) return AiCheck.Fail($"Part {part} of candidate {id} is outside 0–{maxima[part]}.");
                parts[part] = value;
            }

            // 5. One to three short reasons, all text.
            if (!pick.TryGetProperty("reasons", out var reasonsJson) || reasonsJson.ValueKind != JsonValueKind.Array)
                return AiCheck.Fail($"Candidate {id} has no reasons.");
            var reasons = reasonsJson.EnumerateArray()
                .Select(r => ReadText(r) ?? "")
                .ToList();
            if (reasons.Count is < 1 or > 3 || reasons.Any(r => r.Length == 0 || r.Length > MaxReason))
                return AiCheck.Fail($"Candidate {id} needs 1–3 short reasons.");

            picks.Add(new AiPick(id, parts, Base + parts.Values.Sum(), reasons));
        }

        return new AiCheck(new AiRanking(maxima, why, picks), null);
    }

    // A property that is a JSON number with no fraction and fits an int: 20, not 20.5 or "20".
    private static bool TryWhole(JsonElement parent, string name, out int value)
    {
        value = 0;
        return parent.TryGetProperty(name, out var element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out value);
    }

    // A non-empty, short string property, or null.
    private static string? Text(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String)
            return null;
        return ReadText(element);
    }

    // Broken text here throws, and Validate's catch turns that into a failure.
    private static string? ReadText(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.String) return null;
        var text = element.GetString()!.Trim();
        return text.Length is > 0 and <= MaxReason ? text : null;
    }
}
