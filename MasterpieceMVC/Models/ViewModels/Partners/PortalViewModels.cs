using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Models.ViewModels.Partners;

/// <summary>The sidebar of the partner portal. It has its own small queries, so no page loads everything just to draw it.</summary>
public sealed record PortalNav(int PartnerId, string Name, PartnerTypeInfo Type, bool Live, bool Suspended, bool Paused, int NewRequests, int Notices, IReadOnlyList<PortalSection> Sections)
{
    /// <summary>What the coloured dot under the business name says.</summary>
    public string State => Suspended ? "Suspended" : Paused ? "Requests paused" : Live ? "Live on Gather" : "Not visible yet";
}

/// <summary>One item of the sidebar. More than one page means tabs above the content.</summary>
public sealed record PortalSection(string Label, string Icon, IReadOnlyList<PortalPage> Pages)
{
    public bool Has(string? action) => Pages.Any(page => page.Action == action);
}

public sealed record PortalPage(string Action, string Label, string Controller = "Workspace");

/// <summary>The first page of the portal: what needs an answer, what is coming, and how complete the page is.</summary>
public sealed class OverviewViewModel
{
    public required string PartnerName { get; init; }
    public required string FirstName { get; init; }
    public required PartnerTypeInfo Type { get; init; }
    public required DateTime Now { get; init; }
    public required IReadOnlyList<OverviewTask> Tasks { get; init; }
    /// <summary>Confirmed bookings from now on, soonest first.</summary>
    public required IReadOnlyList<UpcomingBooking> Bookings { get; init; }
    public required IReadOnlyList<OverviewDay> Days { get; init; }
    public required IReadOnlyList<OverviewFigure> Figures { get; init; }
    public required IReadOnlyList<ReadyItem> Ready { get; init; }
    public required IReadOnlyList<ActivityLine> Recent { get; init; }

    public UpcomingBooking? Next => Bookings.Count > 0 ? Bookings[0] : null;
    public int ReadyPercent => Ready.Count == 0 ? 100 : Ready.Count(item => item.Done) * 100 / Ready.Count;
    public string Greeting => Now.Hour switch { < 5 => $"still up, {FirstName}?", < 12 => $"good morning, {FirstName}", < 18 => $"good afternoon, {FirstName}", _ => $"good evening, {FirstName}" };
}

/// <summary>Something the partner should do now.</summary>
public sealed record OverviewTask(string Icon, string Title, string Text, string Link, string Button, bool Urgent = false);

/// <summary>A confirmed booking. RequestId is null for seats the partner booked by hand on a session.</summary>
public sealed record UpcomingBooking(int? RequestId, DateOnly Date, TimeOnly? Time, string Title, int People, string? Detail)
{
    /// <summary>"Today", "Tomorrow" or "In 5 days".</summary>
    public string Countdown(DateOnly today) => (Date.DayNumber - today.DayNumber) switch { <= 0 => "Today", 1 => "Tomorrow", var days => $"In {days} days" };
}

/// <summary>One day of the next two weeks. Room is the number of places on that day, only where Gather knows it (activity sessions).</summary>
public sealed record OverviewDay(DateOnly Date, int People, int Bookings, int? Room);
public sealed record OverviewFigure(string Value, string Label, string? Note = null);
public sealed record ReadyItem(string Label, bool Done, string Action);
public sealed record ActivityLine(int RequestId, string Text, string Room, DateTime At, string Tone);
