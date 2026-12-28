using System.Globalization;

namespace MasterpieceMVC.Helpers;

/// <summary>Small text rules every page shares: initials, prices, dates and picture addresses.</summary>
public static class PageText
{
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    /// <summary>"Lina’s", and "Spark Celebrations’" after an s.</summary>
    public static string Own(string name) => name + (name.EndsWith('s') ? "’" : "’s");

    public static string Initials(string? name)
    {
        var words = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(words.Take(2).Select(word => word[0])).ToUpperInvariant();
    }

    /// <summary>"3 hours ago"; after two weeks the date.</summary>
    public static string Ago(DateTime utc) => (DateTime.UtcNow - utc) switch
    {
        { TotalMinutes: < 2 } => "just now",
        { TotalMinutes: < 60 } gone => $"{(int)gone.TotalMinutes} minutes ago",
        { TotalHours: < 2 } => "an hour ago",
        { TotalHours: < 24 } gone => $"{(int)gone.TotalHours} hours ago",
        { TotalDays: < 2 } => "yesterday",
        { TotalDays: < 14 } gone => $"{(int)gone.TotalDays} days ago",
        _ => "on " + LongDate(utc)
    };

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

    /// <summary>"Sat, Dec 12"</summary>
    public static string AmericanDay(DateOnly day) => day.ToString("ddd, MMM d", En);

    /// <summary>"18:30" → "6:30 PM"</summary>
    public static string AmericanTime(string time) =>
        TimeOnly.TryParse(time, En, out var value) ? value.ToString("h:mm tt", En) : time;

    /// <summary>A saved UTC time as "Dec 12, 6:30 PM" in Amman.</summary>
    public static string DayAndTime(DateTime utc) => InAmman(utc).ToString("MMM d, h:mm tt", En);

    /// <summary>A saved UTC time as "6:30 PM" in Amman.</summary>
    public static string Time(DateTime utc) => InAmman(utc).ToString("h:mm tt", En);

    /// <summary>The day in Amman of a saved UTC time.</summary>
    public static DateOnly Day(DateTime utc) => DateOnly.FromDateTime(InAmman(utc));

    private static DateTime InAmman(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Amman);

    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");

    // British English shortens September to four letters.
    private static string Month(int month) => month == 9 ? "Sept" : En.DateTimeFormat.GetAbbreviatedMonthName(month);

    /// <summary>"Saturday 26 Dec"</summary>
    public static string FullDay(DateOnly day) => $"{day.ToString("dddd d", En)} {Month(day.Month)}";

    /// <summary>An hour from 0 to 24: "7 PM", "12 AM".</summary>
    public static string Hour(int hour) => $"{(hour % 12 == 0 ? 12 : hour % 12)} {(hour is >= 12 and < 24 ? "PM" : "AM")}";

    /// <summary>Only web addresses and files of this site may be used as a picture; anything else becomes null.</summary>
    public static string? ImageUrl(string? url)
    {
        var text = (url ?? "").Trim();
        if (text.Length == 0) return null;
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return text;
        return text.Split('/')[0].Contains(':') ? null : text;
    }
}
