namespace MasterpieceMVC.Models.Entities;

/// <summary>One member’s answers for one room. A draft until it is submitted.</summary>
public class Preference
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    /// <summary>JOD per person; the group’s lowest maximum is the eligibility ceiling</summary>
    public decimal Budget { get; set; }
    /// <summary>Preferred neighbourhood</summary>
    public string? Area { get; set; }
    /// <summary>Trips only; null means anywhere. One of: north, central, south.</summary>
    public string? Region { get; set; }
    public decimal? OriginLatitude { get; set; }
    public decimal? OriginLongitude { get; set; }
    public short? MaxDistance { get; set; }
    /// <summary>One of: km, minutes.</summary>
    public string DistanceUnit { get; set; } = "km";
    /// <summary>The “anything else?” sentence</summary>
    public string? Details { get; set; }
    /// <summary>JSON list of chips read from the sentence, e.g. QUIET</summary>
    public string? Limits { get; set; }
    public bool WantsGuide { get; set; }
    /// <summary>"What matters most this time?" Free text; read by the AI on Day 5.</summary>
    public string? Wishes { get; set; }
    /// <summary>JSON object with the saved focus labels for the current wish.</summary>
    public string? WishFocus { get; set; }
    /// <summary>Null means still a draft</summary>
    public DateTime? SubmittedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public RoomMember Member { get; set; } = null!;

    public ICollection<PreferenceSlot> PreferenceSlots { get; set; } = [];
    public ICollection<PreferenceChoice> PreferenceChoices { get; set; } = [];
}
