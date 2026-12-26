using System.Text.RegularExpressions;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Models.ViewModels.Home;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Services.Partners;

/// <summary>The visible partners and places as cards for the homepage and "New to town".</summary>
public partial class DiscoveryService(ProviderQueryService providers, DesignCatalog design)
{
    // The town page asks once for each of its four sections.
    private IReadOnlyList<ProviderCardDto>? _cards;

    private async Task<IReadOnlyList<ProviderCardDto>> CardsAsync(CancellationToken token) => _cards ??= await providers.CardsAsync(token);

    public async Task<DiscoveryViewModel> HomeAsync(CancellationToken token) => new()
    {
        Cards = (await CardsAsync(token)).Select(Card).ToList(),
        Look = design.LocalPhoto("terrace")
    };

    /// <summary>section: Food, Activities, Culture or Meet. An admin may put a place in a section by hand.</summary>
    public async Task<DiscoveryViewModel> TownAsync(string section, string look, CancellationToken token) => new()
    {
        Cards = (await CardsAsync(token)).Where(provider => TownSection(provider) == section).Select(Card).ToList(),
        Look = design.LocalPhoto(look),
        OnTownPage = true
    };

    private static string TownSection(ProviderCardDto provider) => provider.TownSection switch
    {
        "local_favorites" => "Food",
        "things_to_do" => "Activities",
        "cultural_spots" => "Culture",
        "meeting_places" => "Meet",
        _ => Category(provider) is "Outdoors" ? "Activities" : Category(provider)
    };

    private static DiscoveryCard Card(ProviderCardDto provider) => new(provider.Id, provider.Name, Category(provider),
        string.IsNullOrEmpty(provider.Area) ? provider.City ?? "" : provider.Area, provider.Price, PageText.ImageUrl(provider.Photo),
        provider.Type == "restaurant" ? "View photos & menu" : "View photos & details",
        provider.Destination ? "tourism" : provider.PlanType ?? provider.Type);

    private static string Category(ProviderCardDto provider)
    {
        if (provider.Type == "restaurant") return "Food";
        if (provider.Type is "events" or "guide") return "Meet";
        var words = string.Join(' ', [provider.Category, .. provider.Tags]);
        if (CultureWords().IsMatch(words)) return "Culture";
        return provider.Destination || OutdoorWords().IsMatch(words) ? "Outdoors" : "Activities";
    }

    [GeneratedRegex("museum|cultur|heritage|histor|archaeolog|gallery", RegexOptions.IgnoreCase)]
    private static partial Regex CultureWords();

    [GeneratedRegex("outdoor|hiking|cycling|nature", RegexOptions.IgnoreCase)]
    private static partial Regex OutdoorWords();
}
