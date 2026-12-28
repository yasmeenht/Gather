using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Models.ViewModels.Home;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Services.Partners;

/// <summary>A small, mixed choice of the visible partners and places as cards for the homepage.</summary>
public class DiscoveryService(ProviderQueryService providers, DesignCatalog design)
{
    public const int HomeCards = 12;

    // The homepage tour, in this order: how wide the card is, and which part of the photo it shows.
    // One that is hidden or gone is skipped, and another visible place fills the row.
    private static readonly (string Name, bool Wide, string Focus)[] Featured =
    [
        ("Wadi Rum Camp", true, "52% 60%"), ("Nour Al Balad Café", false, "24% 70%"), ("Strike Bowling Lounge", false, "55% 50%"),
        ("Sunset at the Citadel", true, "50% 60%"), ("Umm Qais Terrace Restaurant", false, "56% 50%"), ("Street Art Walk", false, "50% 62%"),
        ("Dead Sea Float", true, "50% 60%"), ("Petal & Paper Events", false, "50% 40%"), ("Dice & Co. Board-Game Café", true, "96% 50%"),
        ("Kanoon Fireside Grill", false, "52% 60%"), ("Jerash Ruins", true, "50% 55%"), ("Sami Hijazi · Northern Trails", false, "68% 60%")
    ];

    public async Task<DiscoveryViewModel> HomeAsync(CancellationToken token) => new()
    {
        Cards = Choose(await providers.CardsAsync(token)).Select(Card).ToList(),
        Look = design.LocalPhoto("terrace")
    };

    /// <summary>The featured ones first, then one of each kind in turn. No photo appears twice.</summary>
    public static List<ProviderCardDto> Choose(IReadOnlyList<ProviderCardDto> all)
    {
        var featured = Featured.Select(place => all.FirstOrDefault(card => card.Name == place.Name)).OfType<ProviderCardDto>();
        var others = all.GroupBy(card => card.Destination ? "destination" : card.Type)
            .SelectMany(kind => kind.Select((card, turn) => (card, turn))).OrderBy(row => row.turn).Select(row => row.card);
        return featured.Concat(others).Where(card => !string.IsNullOrEmpty(card.Photo)).DistinctBy(card => card.Photo).Take(HomeCards).ToList();
    }

    private static DiscoveryCard Card(ProviderCardDto provider)
    {
        var (_, wide, focus) = Featured.FirstOrDefault(place => place.Name == provider.Name);
        return new(provider.Id, provider.Name, Kind(provider), string.IsNullOrEmpty(provider.Area) ? provider.City ?? "" : provider.Area, provider.Price,
            PageText.ImageUrl(provider.Photo), provider.Type == "restaurant" ? "View photos & menu" : "View photos & details", wide, focus ?? "50% 50%");
    }

    /// <summary>An administrator may have put a place in a section by hand; otherwise its own category says what it is.</summary>
    private static string Kind(ProviderCardDto provider) => provider.TownSection switch
    {
        "local_favorites" => "Food",
        "things_to_do" => "Activity",
        "cultural_spots" => "Culture",
        "meeting_places" => "Meeting place",
        _ when provider.Destination => "Destination",
        _ when provider.Type == "restaurant" => provider.Category?.StartsWith("Café", StringComparison.Ordinal) == true ? "Café" : "Restaurant",
        _ => provider.Category?.Split('·')[0].Trim() is { Length: > 0 } category ? category : "Activity"
    };
}
