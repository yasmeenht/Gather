namespace MasterpieceMVC.Models.ViewModels.Shared;

/// <summary>Shown above a locked plan after its activity session was cancelled. Replacement is only the partner's suggestion.</summary>
public sealed record CancelledPlanViewModel(string Activity, string Partner, string? Reason, string? Replacement);
