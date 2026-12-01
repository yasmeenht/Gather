namespace MasterpieceMVC.Models.Entities;

/// <summary>The bell: invitations, nudges, votes to cast, provider replies and admin notices to a partner.</summary>
public class Notification
{
    public int Id { get; set; }
    /// <summary>Who sees it</summary>
    public int UserId { get; set; }
    /// <summary>Who caused it</summary>
    public int? ActorId { get; set; }
    /// <summary>One of: room_invite, your_turn, nudge, vote_open, plan_locked, offer, reply, request_status, partner_notice.</summary>
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Detail { get; set; }
    public int? RoomId { get; set; }
    public int? RequestId { get; set; }
    /// <summary>The workspace a notice appears in</summary>
    public int? PartnerId { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser User { get; set; } = null!;
    public ApplicationUser? Actor { get; set; }
    public Room? Room { get; set; }
    public PartnerRequest? Request { get; set; }
    public Partner? Partner { get; set; }
}
