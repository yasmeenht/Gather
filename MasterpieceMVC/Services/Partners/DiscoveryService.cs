using System.Text.RegularExpressions;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Models.ViewModels.Home;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Services.Partners;

/// <summary>The visible partners and places as cards for the homepage and "New to town".</summary>
public partial class DiscoveryService(ProviderCatalog catalog, DesignCatalog design)
{
    public async Task<DiscoveryViewModel> HomeAsync(CancellationToken token) => new()
    {
        Cards = (await catalog.AllAsync(token)).Select(Card).ToList(),
        Look = design.LocalPhoto("terrace")
    };

    /// <summary>section: Food, Activities, Culture or Meet. An admin may put a place in a section by hand.</summary>
    public async Task<DiscoveryViewModel> TownAsync(string section, string look, CancellationToken token) => new()
    {
        Cards = (await catalog.AllAsync(token)).Where(provider => TownSection(provider) == section).Select(Card).ToList(),
        Look = design.LocalPhoto(look),
        OnTownPage = true
    };

    private static string TownSection(ProviderDto provider) => provider.TownSection switch
    {
        "local_favorites" => "Food",
        "things_to_do" => "Activities",
        "cultural_spots" => "Culture",
        "meeting_places" => "Meet",
        _ => Category(provider) is "Outdoors" ? "Activities" : Category(provider)
    };

    private static DiscoveryCard Card(ProviderDto provider)
    {
        var profile = provider.Workspace.Profile;
        var photos = provider.Workspace.Gallery;
        var photo = photos.FirstOrDefault(item => item.Cover) ?? photos.FirstOrDefault();
        return new DiscoveryCard(provider.Id, profile.Name, Category(provider),
            string.IsNullOrEmpty(profile.Area) ? profile.City ?? "" : profile.Area, profile.Price, PageText.ImageUrl(photo?.Url),
            provider.Type == "restaurant" ? "View photos & menu" : "View photos & details",
            provider.Destination ? "tourism" : string.IsNullOrEmpty(provider.PlanType) ? provider.Type : provider.PlanType);
    }

    private static string Category(ProviderDto provider)
    {
        if (provider.Type == "restaurant") return "Food";
        if (provider.Type is "events" or "guide") return "Meet";
        var profile = provider.Workspace.Profile;
        var words = string.Join(' ', [profile.Category, provider.Category, .. profile.Cuisine ?? [], .. profile.Tags ?? []]);
        if (CultureWords().IsMatch(words)) return "Culture";
        return provider.Destination || OutdoorWords().IsMatch(words) ? "Outdoors" : "Activities";
    }

    [GeneratedRegex("museum|cultur|heritage|histor|archaeolog|gallery", RegexOptions.IgnoreCase)]
    private static partial Regex CultureWords();

    [GeneratedRegex("outdoor|hiking|cycling|nature", RegexOptions.IgnoreCase)]
    private static partial Regex OutdoorWords();
}
