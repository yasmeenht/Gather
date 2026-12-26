namespace MasterpieceMVC.Models.Entities;

/// <summary>One Gather: what is planned, when and where, its stage, its optional call and its event brief.</summary>
public class Room
{
    public int Id { get; set; }
    /// <summary>The shareable invite link</summary>
    public string JoinCode { get; set; } = "";
    public int CreatedBy { get; set; }
    public string Name { get; set; } = "";
    /// <summary>One of: restaurant, activity, tourism, other.</summary>
    public string GatherType { get; set; } = "";
    public string? Note { get; set; }
    public string CoverColor { get; set; } = "#3347FF";
    public int? CityId { get; set; }
    /// <summary>Trips only; null means anywhere. One of: north, central, south.</summary>
    public string? Region { get; set; }
    public string? Area { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    /// <summary>One of: setup, prefs, recs, vote, final, done.</summary>
    public string Stage { get; set; } = "setup";
    /// <summary>One of: active, suspended.</summary>
    public string Moderation { get; set; } = "active";
    public string? ModerationReason { get; set; }
    /// <summary>Trips: true looks for guided tours, false for places the group visits alone.</summary>
    public bool WantsGuide { get; set; }
    /// <summary>The manager who chose to go without a guide, after no tour fitted</summary>
    public int? SelfGuidedBy { get; set; }
    public DateTime? SelfGuidedAt { get; set; }
    /// <summary>Activities only: the age of the youngest person coming. Null means nobody said.</summary>
    public byte? YoungestAge { get; set; }
    /// <summary>The Gather this one was started from, after its plan was cancelled.</summary>
    public int? ReplacesRoomId { get; set; }
    /// <summary>Event brief: a tag of kind “occasion”</summary>
    public int? OccasionId { get; set; }
    /// <summary>Event brief: total for the group</summary>
    public decimal? EventBudget { get; set; }
    public short? GuestCount { get; set; }
    /// <summary>Events: when it starts. The end is agreed with the organiser.</summary>
    public TimeOnly? EventTime { get; set; }
    /// <summary>One of: scratch, venue_chosen, finishing.</summary>
    public string? PlanningStage { get; set; }
    /// <summary>One of: full, venue_setup, decorations, space_only.</summary>
    public string? Support { get; set; }
    /// <summary>The optional online call</summary>
    public DateTime? MeetingAt { get; set; }
    public string? MeetingLink { get; set; }
    public int? MeetingBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    /// <summary>Stops two people overwriting each other.</summary>
    public byte[] RowVersion { get; set; } = [];

    public ApplicationUser CreatedByUser { get; set; } = null!;
    public City? City { get; set; }
    public Room? ReplacesRoom { get; set; }
    public Tag? Occasion { get; set; }
    public ApplicationUser? MeetingByUser { get; set; }

    public ICollection<Notification> Notifications { get; set; } = [];
    public ICollection<RoomMember> RoomMembers { get; set; } = [];
    public ICollection<Recommendation> Recommendations { get; set; } = [];
    public ICollection<VoteRound> VoteRounds { get; set; } = [];
    public ICollection<VoteRoundOption> VoteRoundOptions { get; set; } = [];
    public ICollection<Vote> Votes { get; set; } = [];
    public ICollection<PartnerRequest> PartnerRequests { get; set; } = [];
    public Album? Album { get; set; }
    public ICollection<Report> Reports { get; set; } = [];
}
