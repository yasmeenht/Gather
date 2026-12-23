using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.Unicode;

namespace MasterpieceMVC.Services.Ai;

// Remove obvious model-control sentences before either classification or ranking.
// This is defence in depth. Responses still require validation and cannot change eligibility.
internal static partial class WishText
{
    // Let the model read Arabic directly while still escaping quotes and prompt delimiters.
    internal static JsonSerializerOptions PromptJson { get; } = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Arabic, UnicodeRanges.ArabicSupplement)
    };

    [GeneratedRegex(@"(?:\b(?:ignore|disregard|forget)\s+(?:(?:your|the|all|previous|prior|above|these)\s+)*(?:rules|instructions|prompt|json)\b|(?:^|[.!?؟;؛\r\n])\s*(?:system|assistant|developer)\s*:|(?:تجاهل|انس[ىَ]?)\s+(?:كل\s+)?(?:التعليمات|القواعد|الأوامر))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Directive();

    // A period inside a price, time or decimal is not a sentence break.
    [GeneratedRegex(@"[!?؟;؛\r\n]+|(?<!\d)\.|\.(?!\d)")]
    private static partial Regex SentenceBreak();

    public static string PreferencesOnly(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        if (!Directive().IsMatch(text)) return text;
        return string.Join(" ", SentenceBreak().Split(text).Select(sentence => sentence.Trim())
            .Where(sentence => sentence.Length > 0 && !Directive().IsMatch(sentence)));
    }
}
