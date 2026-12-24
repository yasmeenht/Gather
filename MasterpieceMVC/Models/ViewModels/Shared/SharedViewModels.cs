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
}
