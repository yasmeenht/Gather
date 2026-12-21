using System.Text.RegularExpressions;

namespace MasterpieceMVC.Services.Ai;

/// <summary>
/// Batch 10: free AI prose may only use friendly connecting words, so it cannot add a fact C# did not supply
/// (no food, activities, weather, time of day, money or who pays). Every fact is a placeholder that C# fills in.
/// A reply with any other word is rejected and the feature falls back to its template.
/// </summary>
public static partial class PlainWording
{
    private static readonly HashSet<string> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        // people and the group
        "we", "we're", "we'll", "us", "our", "you", "you're", "your", "everyone", "everybody", "all", "group", "crew",
        "friends", "together", "who", "with",
        // plan words
        "plan", "plans", "planned", "set", "ready", "locked", "decided", "picked", "chosen", "meet", "meeting", "join",
        "joining", "come", "coming", "see", "there", "here", "map", "details", "below", "check", "open", "link",
        "save", "saved", "date", "place", "spot", "day",
        // memory words
        "memory", "memories", "moment", "moments", "shared", "share", "kept", "keep", "album", "remember", "remembered",
        "gathered", "gathering", "met", "says", "captured", "photos", "photo", "story", "worth", "again", "time",
        // connecting words
        "a", "an", "the", "and", "or", "but", "so", "at", "on", "in", "of", "for", "to", "from", "by", "it", "it's",
        "is", "are", "was", "were", "be", "been", "this", "that", "these", "those", "if", "can", "could", "let",
        "let's", "me", "know", "make", "made", "it", "up", "just", "one", "more", "really", "such", "so", "very",
        "what", "when", "where", "how", "now", "soon", "then", "looking", "forward", "wait", "can't", "don't", "forget",
        // tone
        // (no weather, temperature or claims about how people felt: "warm", "happy", "enjoyed", "loved" are out)
        "hey", "hi", "hello", "great", "good", "lovely", "wonderful", "fun", "nice", "glad",
        "thanks", "thank", "cheers", "yay", "finally", "here's", "that's", "it's"
    };

    /// <summary>The allowed words, for the model's instructions.</summary>
    public static string ForPrompt => string.Join(", ", Words.Order(StringComparer.OrdinalIgnoreCase));

    /// <summary>True when, outside its placeholders, the text uses only the allowed words and plain punctuation.</summary>
    public static bool UsesOnlyPlainWords(string text)
    {
        var bare = Placeholder().Replace(text, " ").Replace('’', '\'');
        if (Disallowed().IsMatch(bare)) return false;
        return Word().Matches(bare).All(match => Words.Contains(match.Value));
    }

    [GeneratedRegex(@"\{[a-z]+\}")] private static partial Regex Placeholder();
    [GeneratedRegex(@"[\p{L}]+(?:'[\p{L}]+)?")] private static partial Regex Word();
    // Digits, links, symbols and anything that could carry an address or a price.
    [GeneratedRegex(@"[\d@#$%&*_=+<>/\\|~`\[\]{}^]")] private static partial Regex Disallowed();
}
