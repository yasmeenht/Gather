namespace MasterpieceMVC.Models.Entities;

/// <summary>
/// Where a partner request stands. The last five end it, and each one says who ended it:
/// the partner (declined, cancelled), the group (withdrawn), nobody in time (expired), or another organiser's offer (closed).
/// </summary>
public static class RequestStatus
{
    public const string New = "new", InProgress = "in_progress", Confirmed = "confirmed",
        Declined = "declined", Withdrawn = "withdrawn", Cancelled = "cancelled", Expired = "expired", Closed = "closed";

    /// <summary>A room may have one live request per partner. The same list is in UX_partner_requests_one_live.</summary>
    public static readonly string[] Live = [New, InProgress, Confirmed];

    public static bool IsPending(string status) => status is New or InProgress;
    public static bool IsLive(string status) => Live.Contains(status);

    public static string Label(string status) => status switch
    {
        InProgress => "In progress",
        Confirmed => "Confirmed",
        Declined => "Declined",
        Withdrawn => "Withdrawn",
        Cancelled => "Cancelled",
        Expired => "Expired",
        Closed => "Another organiser chosen",
        _ => "New"
    };
}
