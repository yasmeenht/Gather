using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Memories;

namespace MasterpieceMVC.Models.ViewModels.Memories;

/// <summary>The Archive page: every finished Gather of the signed-in person.</summary>
public class ArchiveViewModel
{
    /// <summary>"all", "restaurant", "activity" or "tourism".</summary>
    public string Filter { get; set; } = "all";
    public int Gathers { get; set; }
    public int Memories { get; set; }
    public int Friends { get; set; }
    public List<ArchiveItemViewModel> Items { get; set; } = [];

    public PhotoViewModel FrontPhoto { get; set; } = null!;
    public PhotoViewModel BackPhoto { get; set; } = null!;
}

/// <summary>One Gather on the timeline.</summary>
public class ArchiveItemViewModel
{
    public GalleryAlbumRow Album { get; set; } = null!;
    public string TypeLabel { get; set; } = "";
    /// <summary>Only on the first Gather of a month, for example "Nov 2026".</summary>
    public string? NewMonth { get; set; }
    public string Day { get; set; } = "";
    public string Month { get; set; } = "";
    public string Year { get; set; } = "";
    public List<AvatarViewModel> People { get; set; } = [];
    /// <summary>Shown when the album has no photos yet.</summary>
    public PhotoViewModel DrawnCover { get; set; } = null!;
}
