namespace MasterpieceMVC.Models.Entities;

/// <summary>Everyone invited to or joined in a room, including an email with no account yet.</summary>
public class RoomMember
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    /// <summary>Null until an invited email registers</summary>
    public int? UserId { get; set; }
    /// <summary>Only for invitations by email</summary>
    public string? Email { get; set; }
    /// <summary>One of: manager, member, guest.</summary>
    public string Role { get; set; } = "member";
    /// <summary>One of: invited, joined, declined, revoked.</summary>
    public string Status { get; set; } = "invited";
    /// <summary>Null when they opened the join link</summary>
    public int? InvitedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? JoinedAt { get; set; }
    public string? Rsvp { get; set; }
    /// <summary>When this person pinned the finished Gather to their profile</summary>
    public DateTime? PinnedAt { get; set; }

    public Room Room { get; set; } = null!;
    public ApplicationUser? User { get; set; }
    public ApplicationUser? InvitedByUser { get; set; }

    public Preference? Preference { get; set; }
    public ICollection<Vote> Votes { get; set; } = [];
}
