using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Requests;

namespace MasterpieceMVC.Models.ViewModels.Partners;

/// <summary>What the address of the request list says: which tab, a search text, the order and the page.</summary>
public sealed class RequestFilter
{
    public static readonly (string Id, string Label)[] Views = [("waiting", "Waiting for you"), ("upcoming", "Confirmed"), ("past", "Past"), ("ended", "Not happening"), ("all", "All")];
    public static readonly (string Id, string Label)[] Sorts = [("newest", "Newest request"), ("date", "Date of the plan"), ("size", "Largest group")];

    public string? View { get; set; }
    public string? Q { get; set; }
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
}

public sealed record RequestRow(int Id, string Room, string From, DateOnly Date, TimeOnly? Time, int People, string Status, string Label,
    string? Detail, string? LastMessage, bool Unread, DateTime CreatedAt)
{
    public string Tone => StatusTone.Of(Status);
}

public sealed class RequestListViewModel
{
    public required RequestFilter Filter { get; init; }
    public required IReadOnlyDictionary<string, int> Counts { get; init; }
    public required IReadOnlyList<RequestRow> Rows { get; init; }
    public required int Found { get; init; }
    public required int Pages { get; init; }
}

/// <summary>One request on its own page: the facts, everything that happened, and the conversation.</summary>
public sealed class RequestPageViewModel
{
    public required HubInquiryDto Request { get; init; }
    public required string Status { get; init; }
    public required bool Events { get; init; }
    public required bool CanAnswer { get; init; }
    public required bool ReadOnly { get; init; }
    /// <summary>Events: whose turn it is in the studio. Null while there is none.</summary>
    public string? Turn { get; init; }
    public required bool HasItems { get; init; }
    public required string? Session { get; init; }
    public required int? SeatsLeft { get; init; }
    /// <summary>Tour guide: the language the group asked for.</summary>
    public string? Language { get; init; }
    /// <summary>Restaurant: seats for Gather that stay free during this visit, without this group.</summary>
    public int? RoomLeft { get; init; }
    /// <summary>Restaurant: the average price per person the group saw, and the offer inside it.</summary>
    public decimal? Price { get; init; }
    public string? Discount { get; init; }
    public required IReadOnlyList<ThreadLine> Thread { get; init; }

    public int Id => int.Parse(Request.Id);
    public bool IsBrief => Request.Plan?.Intent == "brief";
    public DateOnly Date => DateOnly.ParseExact(Request.Date, "yyyy-MM-dd");
}

/// <summary>A message, or (when Side is null) something that happened.</summary>
public sealed record ThreadLine(string? Side, string Text, DateTime At, string? Tone = null);

public static class StatusTone
{
    /// <summary>The colour of a status everywhere in the portal.</summary>
    public static string Of(string status) => status switch { "new" => "new", "in_progress" => "open", "confirmed" => "good", _ => "ended" };
}

/// <summary>A month of the partner's calendar with one selected day.</summary>
public sealed class CalendarViewModel
{
    public required DateOnly Month { get; init; }
    public required DateOnly Selected { get; init; }
    public required DateOnly Today { get; init; }
    public required IReadOnlyList<CalendarDay> Days { get; init; }
    public required IReadOnlyList<CalendarEntry> Entries { get; init; }
    /// <summary>Restaurant: the busiest moment of the selected day.</summary>
    public string? Seats { get; init; }
    public required bool TakesRequests { get; init; }
    public required bool ReadOnly { get; init; }
    public required bool HasSessions { get; init; }
    /// <summary>A guide: the sessions are the fixed dates of tours.</summary>
    public bool Tours { get; init; }

    public CalendarDay Day => Days.First(day => day.Date == Selected);
}

public sealed record CalendarDay(DateOnly Date, bool InMonth, bool Blocked, string? Note, int Bookings, int People, int Waiting, int Sessions);

/// <summary>A line of the selected day. Kind: booking, waiting or session.</summary>
public sealed record CalendarEntry(string Kind, TimeOnly? Time, string Title, string Text, int? RequestId, TimeOnly? Until = null);

public sealed record NoticesViewModel(IReadOnlyList<BellNotificationDto> Items, int Unread, int Page, int Pages);
