namespace MasterpieceMVC.Models.Entities;

/// <summary>The shortlist of up to three options for a room. The winner also holds the locked final plan.</summary>
public class Recommendation
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public byte Rank { get; set; }
    public int? PartnerId { get; set; }
    public int? PlaceId { get; set; }
    /// <summary>The activity session that fits the group</summary>
    public int? SessionId { get; set; }
    /// <summary>The guided tour, and its fixed date when it has one</summary>
    public int? TourId { get; set; }
    public int? DepartureId { get; set; }
    /// <summary>The request whose event offer is being voted on</summary>
    public int? RequestId { get; set; }
    /// <summary>Name at the time, so later renames do not rewrite history</summary>
    public string Title { get; set; } = "";
    public string? Area { get; set; }
    public byte MatchScore { get; set; }
    public decimal? EstimatedSpend { get; set; }
    /// <summary>JSON list: the “why it fits” lines</summary>
    public string? Reasons { get; set; }
    /// <summary>JSON points and maximums used to display the score.</summary>
    public string? Scores { get; set; }
    public string? RuleScores { get; set; }
    public string RankedBy { get; set; } = "rules";
    public string? RankNote { get; set; }
    /// <summary>The locked plan</summary>
    public bool IsFinal { get; set; }
    public DateOnly? PlannedDate { get; set; }
    public TimeOnly? PlannedTime { get; set; }
    public int? LockedBy { get; set; }
    public DateTime? LockedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Room Room { get; set; } = null!;
    public Partner? Partner { get; set; }
    public Place? Place { get; set; }
    public ActivitySession? Session { get; set; }
    public TourPackage? Tour { get; set; }
    public TourDeparture? Departure { get; set; }
    public PartnerRequest? Request { get; set; }
    public ApplicationUser? LockedByUser { get; set; }

    public ICollection<VoteRoundOption> VoteRoundOptions { get; set; } = [];
    public ICollection<Vote> Votes { get; set; } = [];
}
