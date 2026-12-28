using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Models.ViewModels.Partners;

public sealed record OrganizerProfileViewModel(PublicEventProfile Profile, string Tab, bool FromDirectory)
{
    public static readonly (string Id, string Label)[] Tabs =
        [("about", "About"), ("packages", "Packages"), ("past-events", "Past events"), ("features", "Catalogue")];

    public static string TabOrFirst(string? tab) => Tabs.Any(item => item.Id == tab) ? tab! : Tabs[0].Id;
}

/// <summary>The organisers a group can find, narrowed by area, occasion and number of guests.</summary>
public sealed record OrganizerDirectoryViewModel(IReadOnlyList<EventOrganizerCard> All, string? Area, string? Occasion, int? Size)
{
    public IEnumerable<string> Areas => All.SelectMany(card => card.Cities).Distinct().Order();
    public IEnumerable<string> Occasions => All.SelectMany(card => card.Occasions).Distinct();
    public IReadOnlyList<EventOrganizerCard> Shown => All.Where(card =>
        (Area is null or "All" || card.Cities.Contains(Area)) && (Occasion is null or "All" || card.Occasions.Contains(Occasion)) &&
        (Size is null or <= 0 || card.Max >= Size)).ToList();
}

/// <summary>What the About tab shows: contact and address.</summary>
public sealed record EventAboutViewModel(string Email, string Phone, string? Whatsapp, string? Street, string? Area, string City,
    string? MapUrl, decimal? Latitude, decimal? Longitude)
{
    public string Address => string.Join(", ", new[] { Street, Area, City }.Where(text => !string.IsNullOrEmpty(text)));
    public string Map => Helpers.MapLocation.Link(!string.IsNullOrEmpty(MapUrl) ? MapUrl
        : Latitude.HasValue && Longitude.HasValue ? FormattableString.Invariant($"{Latitude},{Longitude}") : "");
}

/// <summary>A list of packages, past events or features. Editing adds the partner's buttons.</summary>
public sealed record EventListViewModel<T>(IReadOnlyList<T> Rows, bool Editing);

public sealed record EventPhotosViewModel(IReadOnlyList<EventPhotoDto> Photos, string Owner, int OwnerId, bool Editing);
