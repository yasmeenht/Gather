namespace MasterpieceMVC.Models.Entities;

/// <summary>Which recommendations can be voted for in a round.</summary>
public class VoteRoundOption
{
    public int VoteRoundId { get; set; }
    public int RecommendationId { get; set; }
    public int RoomId { get; set; }

    public VoteRound VoteRound { get; set; } = null!;
    public Recommendation Recommendation { get; set; } = null!;
    public Room Room { get; set; } = null!;
}
