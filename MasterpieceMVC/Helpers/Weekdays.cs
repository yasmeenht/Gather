namespace MasterpieceMVC.Helpers;

/// <summary>Days of the week in one number: Sunday is 1, Monday 2, … Saturday 64. All days together are 127.</summary>
public static class Weekdays
{
    public const byte All = 127;
    public static readonly string[] Names = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    public static bool Has(byte days, DayOfWeek day) => (days & (1 << (int)day)) != 0;

    /// <summary>Null when a number is not a day or nothing was chosen.</summary>
    public static byte? Pack(IEnumerable<int>? chosen)
    {
        var days = 0;
        foreach (var day in chosen ?? [])
        {
            if (day is < 0 or > 6) return null;
            days |= 1 << day;
        }
        return days == 0 ? null : (byte)days;
    }

    /// <summary>"Every day", "Sun to Thu", "Fri and Sat" or "Mon, Wed, Fri".</summary>
    public static string Text(byte days)
    {
        if ((days & All) == All) return "Every day";
        var chosen = Enumerable.Range(0, 7).Where(day => Has(days, (DayOfWeek)day)).ToList();
        if (chosen.Count > 2 && chosen[^1] - chosen[0] == chosen.Count - 1) return $"{Names[chosen[0]]} to {Names[chosen[^1]]}";
        return chosen.Count == 2 ? $"{Names[chosen[0]]} and {Names[chosen[1]]}" : string.Join(", ", chosen.Select(day => Names[day]));
    }

    /// <summary>Whether a moment lies in a daily time range. A range that ends before it starts runs past midnight and belongs to the day it starts.</summary>
    public static bool Covers(byte days, TimeOnly from, TimeOnly to, DateTime moment)
    {
        var time = TimeOnly.FromDateTime(moment);
        if (from < to) return Has(days, moment.DayOfWeek) && time >= from && time < to;
        return time >= from && Has(days, moment.DayOfWeek) || time < to && Has(days, moment.AddDays(-1).DayOfWeek);
    }
}
