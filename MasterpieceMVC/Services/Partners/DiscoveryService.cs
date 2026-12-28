using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Models.ViewModels.Home;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Services.Partners;

/// <summary>A small, mixed choice of the visible partners and places as cards for the homepage.</summary>
public class DiscoveryService(ProviderQueryService providers, DesignCatalog design)
{
    public const int HomeCards = 12;

    // The homepage tour, in this order. One that is hidden or gone is skipped, and another visible place fills the row.
    private static readonly string[] Featured =
    [
        "Sufra Terrace", "Wadi Rum Camp", "Strike Bowling Lounge", "Jerash Ruins", "Dice & Co. Board-Game Café", "Dead Sea Float",
        "Kanoon Fireside Grill", "Wadi Rummana Trail", "Darat al Funun", "Umm Qais Terrace Restaurant", "Sami Hijazi · Northern Trails", "Petal & Paper Events"
    ];

    public async Task<DiscoveryViewModel> HomeAsync(CancellationToken token) => new()
    {
        Cards = Choose(await providers.CardsAsync(token)).Select(Card).ToList(),
        Look = design.LocalPhoto("terrace")
    };

    /// <summary>The featured ones first, then one of each kind in turn. No photo appears twice.</summary>
    public static List<ProviderCardDto> Choose(IReadOnlyList<ProviderCardDto> all)
    {
        var featured = Featured.Select(name => all.FirstOrDefault(card => card.Name == name)).OfType<ProviderCardDto>();
        var others = all.GroupBy(card => card.Destination ? "destination" : card.Type)
            .SelectMany(kind => kind.Select((card, turn) => (card, turn))).OrderBy(row => row.turn).Select(row => row.card);
        return featured.Concat(others).Where(card => !string.IsNullOrEmpty(card.Photo)).DistinctBy(card => card.Photo).Take(HomeCards).ToList();
    }

    private static DiscoveryCard Card(ProviderCardDto provider) => new(provider.Id, provider.Name, Kind(provider),
        string.IsNullOrEmpty(provider.Area) ? provider.City ?? "" : provider.Area, provider.Price, PageText.ImageUrl(provider.Photo),
        provider.Type == "restaurant" ? "View photos & menu" : "View photos & details");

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
