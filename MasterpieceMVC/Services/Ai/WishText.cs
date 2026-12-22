using System.Text.RegularExpressions;

namespace MasterpieceMVC.Services.Ai;

// Remove obvious model-control sentences before either classification or ranking.
// This is defence in depth. Responses still require validation and cannot change eligibility.
internal static partial class WishText
{
    [GeneratedRegex(@"(?:\b(?:ignore|disregard|forget)\s+(?:(?:your|the|all|previous|prior|above|these)\s+)*(?:rules|instructions|prompt|json)\b|(?:^|[.!?؟;؛\r\n])\s*(?:system|assistant|developer)\s*:|(?:تجاهل|انس[ىَ]?)\s+(?:كل\s+)?(?:التعليمات|القواعد|الأوامر))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Directive();

    public static string PreferencesOnly(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        if (!Directive().IsMatch(text)) return text;
        return string.Join(" ", text.Split(['.', '!', '?', '؟', ';', '؛', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(sentence => !Directive().IsMatch(sentence)));
    }
}
