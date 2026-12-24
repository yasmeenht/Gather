using System.Globalization;

namespace MasterpieceMVC.Helpers;

/// <summary>Small text rules every page shares: initials, prices, dates and picture addresses.</summary>
public static class PageText
{
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    public static string Initials(string? name)
    {
        var words = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(words.Take(2).Select(word => word[0])).ToUpperInvariant();
    }

    /// <summary>4.50 → "4.5"</summary>
    public static string Number(decimal value) => value.ToString("0.##", En);

    /// <summary>"5 JD", "Free" for 0, "Price unavailable" when the price is unknown.</summary>
    public static string Money(decimal? amount) =>
        amount is null ? "Price unavailable" : amount == 0 ? "Free" : Number(amount.Value) + " JD";

    /// <summary>"Sat 12 Dec"</summary>
    public static string ShortDay(DateOnly day) => $"{day.ToString("ddd d", En)} {Month(day.Month)}";

    /// <summary>"Sat, 12 Dec 2026"</summary>
    public static string LongDay(DateOnly day) => $"{day.ToString("ddd, d", En)} {Month(day.Month)} {day.Year}";

    /// <summary>"12 Dec 2026"</summary>
    public static string LongDate(DateTime day) => $"{day.Day} {Month(day.Month)} {day.Year}";

    // British English shortens September to four letters.
    private static string Month(int month) => month == 9 ? "Sept" : En.DateTimeFormat.GetAbbreviatedMonthName(month);

    /// <summary>Only web addresses and files of this site may be used as a picture; anything else becomes null.</summary>
    public static string? ImageUrl(string? url)
    {
        var text = (url ?? "").Trim();
        if (text.Length == 0) return null;
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return text;
        return text.Split('/')[0].Contains(':') ? null : text;
    }
}
