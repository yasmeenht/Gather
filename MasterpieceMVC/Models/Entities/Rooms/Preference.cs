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
    /// <summary>A must, like a diet: a place that says it has stairs is left out. Never shown to the group.</summary>
    public bool NeedsStepFree { get; set; }
    /// <summary>"What would make it great for you?" Free text. Scoring uses only PreferenceWishes, never this text.</summary>
    public string? Wishes { get; set; }
    /// <summary>True when Gather already tried to read this text and the member saw the result.</summary>
    public bool WishChecked { get; set; }
    /// <summary>JSON object with what matters most to this member, see WishLabels.</summary>
    public string? WishFocus { get; set; }
    /// <summary>Null means still a draft</summary>
    public DateTime? SubmittedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public RoomMember Member { get; set; } = null!;

    public ICollection<PreferenceSlot> PreferenceSlots { get; set; } = [];
    public ICollection<PreferenceChoice> PreferenceChoices { get; set; } = [];
    public ICollection<PreferenceWish> PreferenceWishes { get; set; } = [];
}
