using MasterpieceMVC.Models.Dtos.Requests;

namespace MasterpieceMVC.Models.ViewModels.Recommendations;

/// <summary>The offers for an event room.</summary>
public class EventOffersViewModel
{
    public string RoomId { get; set; } = "";
    public string RoomName { get; set; } = "";
    public bool PlanIsLocked { get; set; }
    public EventOffersDto Event { get; set; } = null!;

    /// <summary>The offer that stays open after an action, with the message about it.</summary>
    public int? OpenOffer { get; set; }
    public string? Message { get; set; }
    /// <summary>The offer changed while the manager was reading it.</summary>
    public bool MustReview { get; set; }
}
