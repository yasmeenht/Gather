using System.Text.RegularExpressions;

namespace MasterpieceMVC.Services.Ai;

/// <summary>Checks AI text before anyone can read it.</summary>
public static class AiResponseValidator
{
    public const int MaxReason = 140;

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
