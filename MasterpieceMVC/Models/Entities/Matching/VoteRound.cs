namespace MasterpieceMVC.Models.Entities;

/// <summary>A round of sealed voting. A tie opens a second round between the leaders.</summary>
public class VoteRound
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public byte RoundNo { get; set; }
    /// <summary>One of: open, tied, decided, reset.</summary>
    // Null preserves the historical inference for old rounds.
    public bool? IsTieRevote { get; set; }
    public string Status { get; set; } = "open";
    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }

    public Room Room { get; set; } = null!;

    public ICollection<VoteRoundOption> VoteRoundOptions { get; set; } = [];
    public ICollection<Vote> Votes { get; set; } = [];
}
