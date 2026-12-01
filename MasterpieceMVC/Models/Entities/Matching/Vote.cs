namespace MasterpieceMVC.Models.Entities;

/// <summary>One member’s sealed vote in one round.</summary>
public class Vote
{
    public int Id { get; set; }
    public int VoteRoundId { get; set; }
    public int MemberId { get; set; }
    public int RecommendationId { get; set; }
    public int RoomId { get; set; }
    public DateTime CastAt { get; set; } = DateTime.UtcNow;

    public VoteRound VoteRound { get; set; } = null!;
    public RoomMember Member { get; set; } = null!;
    public Recommendation Recommendation { get; set; } = null!;
    public Room Room { get; set; } = null!;
}
