using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Models.ViewModels.Partners;

/// <summary>
/// The Insights page of one partner. Every number is counted from saved rows. When there is too little to count, the page says so
/// instead of showing a percentage.
/// </summary>
public sealed class InsightsViewModel
{
    public required PartnerTypeInfo Type { get; init; }
    public required InsightPeriod Period { get; init; }
    public required int Requests { get; init; }
    /// <summary>One group may ask twice.</summary>
    public required int Groups { get; init; }
    public required IReadOnlyList<InsightFigure> Figures { get; init; }
    public required IReadOnlyList<InsightBucket> Trend { get; init; }
    public required IReadOnlyList<InsightRow> Outcomes { get; init; }
    public required InsightPath Path { get; init; }
    public required InsightTimes Times { get; init; }
    public required InsightViews Views { get; init; }
    /// <summary>What only this kind of business has: seats, sessions, tours or items.</summary>
    public required IReadOnlyList<InsightBlock> Blocks { get; init; }
    public required IReadOnlyList<OverviewTask> Tips { get; init; }

    public bool IsEmpty => Requests == 0 && Path.Steps.Count == 0 && Path.Suggested == 0 && Views.Total == 0 && Blocks.All(block => block.Rows.Count == 0);
}

/// <summary>The days a page looks at. Previous is the equally long time before it.</summary>
public sealed record InsightPeriod(string Key, string Label, DateOnly From, DateOnly To, DateOnly PreviousFrom)
{
    public static readonly (string Key, string Label)[] Choices = [("weeks", "4 weeks"), ("quarter", "3 months"), ("year", "12 months")];
}

/// <summary>Change: against the time before, only when that time has enough requests to compare.</summary>
public sealed record InsightFigure(string Value, string Label, string? Note = null, int? Change = null);

/// <summary>One column of a chart: a day, a week or a month.</summary>
public sealed record InsightBucket(DateOnly From, DateOnly To, string Label, string Name, int Total, int Part);

/// <summary>What the chart partial needs. Since: columns that end before this day have no data.</summary>
public sealed record InsightChart(string Id, IReadOnlyList<InsightBucket> Buckets, string Total, string Part, string Rest, DateOnly? Since = null)
{
    public int Most => Buckets.Max(bucket => bucket.Total);
}

/// <summary>One line with a bar. Of: the most it could be, when there is a limit.</summary>
public sealed record InsightRow(string Name, decimal Value, string Text, decimal? Of = null);

public sealed record InsightBlock(string Title, string Note, string Empty, IReadOnlyList<InsightRow> Rows);

/// <summary>From a suggestion to a booking. Suggested: how many groups saw this partner; Steps is empty when that is too few to show.</summary>
public sealed record InsightPath(string Title, string Note, int Suggested, IReadOnlyList<InsightRow> Steps);

/// <summary>Requested days and times. Cells: [part of the day][weekday, Sunday first].</summary>
public sealed record InsightTimes(int Counted, int[][] Cells)
{
    public static readonly string[] Parts = ["Before 12:00", "12:00 to 17:00", "17:00 to 21:00", "After 21:00"];
    public bool Enough => Counted >= InsightMath.Enough;
    public int Most => Cells.Max(row => row.Max());
}

/// <summary>Since: the first day Gather counted views. Columns before it have no data, which is not the same as zero.</summary>
public sealed record InsightViews(DateOnly? Since, int Total, int FromPlans, IReadOnlyList<InsightBucket> Buckets)
{
    /// <summary>The columns that have data.</summary>
    public int Known => Buckets.Count(bucket => bucket.To >= Since);
}
