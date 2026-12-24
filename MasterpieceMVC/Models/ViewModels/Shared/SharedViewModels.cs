namespace MasterpieceMVC.Models.ViewModels.Shared;

/// <summary>A round picture, or initials when there is no picture. Used by _Avatar.</summary>
public record AvatarViewModel(string Name, int Color, string? Picture, string CssClass = "");

/// <summary>A card photo: the picture, and the colours and drawing shown while it loads. Used by _PhotoLayers.</summary>
public record PhotoViewModel(string Url, string Scene, string From, string To, string Alt = "")
{
    public string Style => $"--g1:{From};--g2:{To};";
}

/// <summary>One empty, waiting or error card. Used by _EmptyState.</summary>
public class EmptyStateViewModel
{
    public string Title { get; set; } = "";
    public string? Note { get; set; }
    public string? Text { get; set; }
    /// <summary>A small card with one sticker instead of the four room types.</summary>
    public bool Compact { get; set; }
    public string Heading { get; set; } = "h3";
    public string Role { get; set; } = "status";
    public List<(string Tone, string Icon)> Stickers { get; set; } =
        [("cob", "restaurant"), ("mint", "activity"), ("but", "tourism"), ("coral", "other")];
    public string? ButtonText { get; set; }
    public string? ButtonLink { get; set; }
    /// <summary>Used instead of ButtonText when there is more than one button, or a button that saves something.</summary>
    public List<StateButton> Buttons { get; set; } = [];
}

/// <summary>A button of a state card: a link, or a small form when Post is true.</summary>
public record StateButton(string Text, string Link, bool Post = false)
{
    /// <summary>Set when the person has to confirm first.</summary>
    public ConfirmText? Confirm { get; init; }
}

/// <summary>The words of an "are you sure?" box.</summary>
public record ConfirmText(string Title, string Text, string Yes, string Keep);

/// <summary>Fewer than three saved options, or none. Used by _FewOptions.</summary>
public class FewOptionsViewModel
{
    public string RoomId { get; set; } = "";
    public string RoomName { get; set; } = "";
    public string? Message { get; set; }
    public List<OptionViewModel> Options { get; set; } = [];
    public bool CanStartVoting { get; set; }
    public bool ManagerStartsVoting { get; set; }
}

/// <summary>Why there is no shortlist yet, with the one action that helps. Used by _PlanWaiting.</summary>
public record PlanWaitingViewModel(string RoomId, string RoomName, EmptyStateViewModel State);
