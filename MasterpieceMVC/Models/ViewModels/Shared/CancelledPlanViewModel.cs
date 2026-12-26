namespace MasterpieceMVC.Models.ViewModels.Shared;

/// <summary>
/// Shown above a locked plan after the partner cancelled or refused. Replacement is only the partner's suggestion.
/// NextId is the Gather that replaced this one, only for people who are in it.
/// </summary>
public sealed record CancelledPlanViewModel(int RoomId, string Title, string What, string? Reason, string? Replacement, bool SessionGone = false, bool IsEvent = false)
{
    public bool CanReplan { get; init; }
    public int? NextId { get; init; }
    public string? NextName { get; init; }
}
