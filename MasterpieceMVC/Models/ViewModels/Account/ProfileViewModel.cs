using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Accounts;

namespace MasterpieceMVC.Models.ViewModels.Account;

/// <summary>The profile page of the signed-in member.</summary>
public class ProfileViewModel
{
    public ProfileData Data { get; set; } = null!;
    public AvatarViewModel Avatar { get; set; } = null!;
    public IReadOnlyList<ProfileTaggedPhoto> Tagged { get; set; } = [];
    /// <summary>Finished Gathers, newest first.</summary>
    public List<ProfileGather> Gathers { get; set; } = [];
    /// <summary>How many different people were in those Gathers.</summary>
    public int Friends { get; set; }
    public Dictionary<int, PhotoViewModel> PlacePhotos { get; set; } = [];
    /// <summary>How many photos were just posted; null when the page was opened normally.</summary>
    public int? JustAdded { get; set; }
    /// <summary>The last change was refused, so an open dialog stays open.</summary>
    public bool KeepDialog { get; set; }

    public string GatherName(int roomId) => Gathers.FirstOrDefault(gather => gather.RoomId == roomId)?.Name ?? "Shared gallery";
}

public record ProfileGather(int RoomId, string Name, DateTime Date, PhotoViewModel Photo, bool Pinned = false);

/// <summary>One line of the "Pin a Gather" dialog.</summary>
public record PinChoice(int RoomId, string Name, DateTime Date, int Photos, bool Pinned);

/// <summary>The "Saved places" dialog: search results, and which of them are saved already.</summary>
public record SavedPlacesViewModel(string? Query, IReadOnlyList<ProfilePlace> Places, HashSet<int> Saved);

/// <summary>The "Share to a Gather" dialog.</summary>
public record SharePostViewModel(int PostId, IReadOnlyList<ShareGallery> Galleries);
public record ShareGallery(int AlbumId, string Name, string Date);

/// <summary>One post or tagged photo in the large photo view.</summary>
public record LargePhotoViewModel(int Id, string Url, string? Caption, string? Location, string Date, decimal? Ratio,
    IReadOnlyList<string> People, bool Liked, bool IsPost);
