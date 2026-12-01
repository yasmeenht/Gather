namespace MasterpieceMVC.Models.Entities;

/// <summary>A scheduled time for an activity, with its capacity.</summary>
public class ActivitySession
{
    public int Id { get; set; }
    public int ActivityId { get; set; }
    public DateOnly SessionDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public short Capacity { get; set; }
    /// <summary>Updated in the same transaction as session_bookings</summary>
    public short SeatsBooked { get; set; }
    /// <summary>One of: open, cancelled.</summary>
    public string Status { get; set; } = "open";
    /// <summary>Stops two people overwriting each other.</summary>
    public byte[] RowVersion { get; set; } = [];

    public Activity Activity { get; set; } = null!;

    public ICollection<Recommendation> Recommendations { get; set; } = [];
    public ICollection<PartnerRequest> PartnerRequests { get; set; } = [];
    public ICollection<SessionBooking> SessionBookings { get; set; } = [];
}
