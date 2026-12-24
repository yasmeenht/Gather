using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Voting;

/// <summary>The "Lock the final plan" dialog.</summary>
public class LockPlanViewModel
{
    public int RoomId { get; set; }
    public int RecommendationId { get; set; }

    [Required(ErrorMessage = "Pick a date and a time.")]
    [DataType(DataType.Date)]
    public DateOnly? Date { get; set; }

    [Required(ErrorMessage = "Pick a date and a time.")]
    [DataType(DataType.Time)]
    public TimeOnly? Time { get; set; }

    // Only shown, never trusted: the service checks the room's dates and the session again.
    public DateOnly? FirstDay { get; set; }
    public DateOnly? LastDay { get; set; }
    /// <summary>An activity runs at a fixed time, which cannot be changed here.</summary>
    public bool FixedTime { get; set; }
}
