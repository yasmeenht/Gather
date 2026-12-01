namespace MasterpieceMVC.Models.Entities;

/// <summary>Seats held on a session, from a confirmed request or typed in by the partner.</summary>
public class SessionBooking
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    /// <summary>Null for a booking recorded by hand</summary>
    public int? RequestId { get; set; }
    public string? GuestName { get; set; }
    public short Seats { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>Set when the confirmation is undone</summary>
    public DateTime? ReleasedAt { get; set; }

    public ActivitySession Session { get; set; } = null!;
    public PartnerRequest? Request { get; set; }
}
