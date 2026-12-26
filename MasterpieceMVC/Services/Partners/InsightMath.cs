using System.Globalization;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;

namespace MasterpieceMVC.Services.Partners;

/// <summary>A request with the steps of its history, as Insights needs it.</summary>
public sealed record InsightRequest(int Id, int RoomId, string Status, DateOnly Date, TimeOnly? Time, int People, DateTime CreatedAt, IReadOnlyList<InsightStep> Steps)
{
    public bool WasConfirmed => Status == RequestStatus.Confirmed || Steps.Any(step => step.To == RequestStatus.Confirmed);

    /// <summary>Older than the history table, so nobody knows when it was answered.</summary>
    public bool Imported => Steps.Any(step => step.Kind == "imported");

    /// <summary>The first thing the partner did. Null while there is none, or when it is unknown.</summary>
    public TimeSpan? AnsweredAfter => Imported ? null : Steps.Where(step => step.Side == "partner").Select(step => (TimeSpan?)(step.At - CreatedAt)).Min();
}

public sealed record InsightStep(string Kind, string To, string Side, DateTime At);

/// <summary>The calculations of Insights, without a database.</summary>
public static class InsightMath
{
    /// <summary>Below this number a share or a comparison says more about chance than about the business. It also keeps one group's choice private.</summary>
    public const int Enough = 5;

    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    public static InsightPeriod Period(string? key, DateOnly today)
    {
        var (name, label) = InsightPeriod.Choices.FirstOrDefault(choice => choice.Key == key);
        if (name == "year")
        {
            var from = new DateOnly(today.Year, today.Month, 1).AddMonths(-11);
            return new(name, label, from, today, from.AddDays(from.DayNumber - today.DayNumber - 1));
        }
        var days = name == "quarter" ? 91 : 28;
        var start = today.AddDays(1 - days);
        return new(name ?? "weeks", label ?? "4 weeks", start, today, start.AddDays(-days));
    }

    /// <summary>The columns of a chart: days for 4 weeks, weeks for 3 months, months for a year.</summary>
    public static IReadOnlyList<InsightBucket> Buckets(InsightPeriod period, Func<DateOnly, DateOnly, (int Total, int Part)> count)
    {
        var columns = new List<InsightBucket>();
        for (var from = period.From; from <= period.To;)
        {
            var next = period.Key switch { "year" => from.AddMonths(1), "quarter" => from.AddDays(7), _ => from.AddDays(1) };
            var to = next.AddDays(-1) < period.To ? next.AddDays(-1) : period.To;
            var (total, part) = count(from, to);
            columns.Add(period.Key switch
            {
                "year" => new(from, to, from.ToString("MMM", En), from.ToString("MMMM yyyy", En), total, part),
                "quarter" => new(from, to, from.ToString("d MMM", En), $"{from.ToString("d MMM", En)} to {to.ToString("d MMM", En)}", total, part),
                _ => new(from, to, from.ToString("d MMM", En), from.ToString("ddd d MMM", En), total, part)
            });
            from = next;
        }
        return columns;
    }

    /// <summary>The middle value. One very slow answer does not change it, unlike an average.</summary>
    public static TimeSpan? Median(IEnumerable<TimeSpan> values)
    {
        var sorted = values.Order().ToList();
        if (sorted.Count == 0) return null;
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }

    public static string Duration(TimeSpan time) => time switch
    {
        { TotalMinutes: < 1 } => "under a minute",
        { TotalMinutes: < 60 } => Count((int)time.TotalMinutes, "minute"),
        { TotalHours: < 48 } => Count((int)Math.Round(time.TotalHours), "hour"),
        _ => Count((int)Math.Round(time.TotalDays), "day")
    };

    public static string Count(int number, string one, string? many = null) => $"{number.ToString("N0", En)} {(number == 1 ? one : many ?? one + "s")}";

    /// <summary>"3 of 4", or a percentage once there is enough to make one.</summary>
    public static string Share(int part, int whole) => whole >= Enough ? $"{Math.Round(part * 100m / whole):0}%" : $"{part} of {whole}";

    /// <summary>The change in percent. Null when the time before has too little, or lies before the business joined.</summary>
    public static int? Change(int now, int before, bool knewBefore) => knewBefore && before >= Enough ? (int)Math.Round((now - before) * 100m / before) : null;

    /// <summary>How requests ended, in the words of the partner. Only what happened is listed.</summary>
    public static IReadOnlyList<InsightRow> Outcomes(IReadOnlyCollection<InsightRequest> requests, bool events)
    {
        var client = events ? "The customer" : "The group";
        return requests.GroupBy(request => request.Status switch
            {
                RequestStatus.Confirmed => (0, "Confirmed"),
                RequestStatus.New or RequestStatus.InProgress => (1, "Still open"),
                RequestStatus.Declined => (2, "You declined"),
                RequestStatus.Expired when request.Steps.Any(step => step.Side == "partner") => (4, "Ended without a result"),
                RequestStatus.Expired => (3, "Ended without your answer"),
                RequestStatus.Cancelled => (5, "You cancelled after confirming"),
                RequestStatus.Withdrawn when request.WasConfirmed => (6, client + " cancelled after confirming"),
                RequestStatus.Withdrawn => (7, client + " withdrew"),
                _ => (8, "Another organiser was chosen")
            })
            .OrderBy(group => group.Key.Item1).Select(group => new InsightRow(group.Key.Item2, group.Count(), group.Count().ToString(En), requests.Count)).ToList();
    }

    /// <summary>Counts the visits people asked for, by weekday and part of the day. Requests without a time are left out.</summary>
    public static InsightTimes Times(IEnumerable<InsightRequest> requests)
    {
        var cells = Enumerable.Range(0, InsightTimes.Parts.Length).Select(_ => new int[7]).ToArray();
        var counted = 0;
        foreach (var request in requests)
        {
            if (request.Time is not { } time) continue;
            // Two in the night still belongs to the evening before.
            var night = time.Hour < 5;
            var day = night ? request.Date.AddDays(-1) : request.Date;
            cells[night || time.Hour >= 21 ? 3 : time.Hour >= 17 ? 2 : time.Hour >= 12 ? 1 : 0][(int)day.DayOfWeek]++;
            counted++;
        }
        return new(counted, cells);
    }
}
