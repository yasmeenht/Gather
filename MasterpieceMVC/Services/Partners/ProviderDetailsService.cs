using System.Text.RegularExpressions;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Providers;

namespace MasterpieceMVC.Services.Partners;

/// <summary>Prepares the details dialog of a partner or place, and the list of local guides.</summary>
public class ProviderDetailsService(ProviderCatalog catalog)
{
    /// <summary>room and option are set when a member opens the dialog from their plan.</summary>
    public async Task<ProviderDetailsViewModel?> GetAsync(string id, RoomDto? room, RecommendationItemDto? option, CancellationToken token)
    {
        var provider = await catalog.FindAsync(id, token);
        if (provider is null) return null;
        var profile = provider.Workspace.Profile;

        return new ProviderDetailsViewModel
        {
            Provider = provider,
            Category = FirstText(profile.Category, provider.Category, provider.Type),
            Location = provider.Type == "guide" ? profile.City ?? ""
                : string.Join(" · ", new[] { profile.Area, profile.City }.Where(text => !string.IsNullOrEmpty(text))),
            Story = FirstText(provider.Workspace.Service?.Scope, profile.Description, ""),
            Facts = Facts(provider),
            ShowMenu = provider.Type == "restaurant",
            ShowSessions = provider.Type == "activity" && !provider.Destination && provider.PlanType != "other",
            Session = option?.Session is null ? null : $"{PageText.ShortDay(option.Session.Date)} · {option.Session.Time}",
            GroupSize = room?.Members.Count(member => member.Joined) ?? 0,
            PlanIsLocked = room?.Stage == "final",
            Guides = provider.Destination
                ? await GuidesAsync(room is null ? null : int.Parse(room.Id), provider.Name, null, null, token) : null
        };
    }

    /// <summary>Guides who list the place and speak the language. Without a fixed place the person may choose one.</summary>
    public async Task<GuideListViewModel> GuidesAsync(int? roomId, string? place, string? chosenPlace, string? language, CancellationToken token)
    {
        var guides = (await catalog.AllAsync(token))
            .Where(provider => provider.Type == "guide" && provider.Workspace.Service?.Active != false).ToList();
        var wanted = string.IsNullOrEmpty(place) ? chosenPlace : place;

        var matches = guides.Where(guide =>
            (string.IsNullOrEmpty(wanted) || PlacesOf(guide).Any(entry => SamePlace(entry.Name, wanted))) &&
            (string.IsNullOrEmpty(language) || guide.Workspace.Profile.Languages.Contains(language)));

        return new GuideListViewModel
        {
            RoomId = roomId,
            Place = place ?? "",
            ChosenPlace = wanted,
            Language = language,
            Places = guides.SelectMany(PlacesOf).Select(entry => entry.Name).Distinct().Order(StringComparer.Ordinal).ToList(),
            Languages = guides.SelectMany(guide => guide.Workspace.Profile.Languages).Distinct().Order(StringComparer.Ordinal).ToList(),
            Guides = matches.Select(guide => new GuideCardViewModel
            {
                Id = guide.Id,
                Name = guide.Name,
                Scope = guide.Workspace.Service?.Scope,
                Years = guide.Workspace.Profile.Experience is > 0 ? guide.Workspace.Profile.Experience.Value : 5,
                Languages = string.Join(" · ", guide.Workspace.Profile.Languages),
                Photo = guide.Photos.FirstOrDefault(),
                Places = PlacesOf(guide).Where(entry => string.IsNullOrEmpty(wanted) || SamePlace(entry.Name, wanted)).ToList()
            }).ToList()
        };
    }

    /// <summary>"15 JD / group" or "Price by agreement"</summary>
    public static string Rate(ProviderGuidePlaceDto place) => place.Price == 0 ? "Price by agreement"
        : $"{PageText.Number(place.Price)} JD / {(place.RateUnit is "hour" or "session" ? place.RateUnit : "group")}";

    private static List<(string Label, string Value)> Facts(ProviderDto provider)
    {
        if (provider.Type == "guide") return [];
        var profile = provider.Workspace.Profile;
        // Tags are facts the provider wrote; use them for the diet, the atmosphere and the setting.
        List<string> TagsLike(string pattern) => profile.Tags.Where(tag => Regex.IsMatch(tag, pattern, RegexOptions.IgnoreCase)).ToList();
        var setting = TagsLike("indoor|outdoor");

        var rows = new List<(string Label, List<string> Values)>();
        if (provider.Type == "restaurant")
        {
            rows.Add(("Cuisine", profile.Cuisine.ToList()));
            rows.Add(("Dietary options", TagsLike("vegetarian|vegan|gluten|allerg")));
            rows.Add(("Atmosphere", TagsLike("quiet|lively|rooftop|garden")));
            rows.Add(("Setting", setting));
        }
        else if (provider.Type == "events")
        {
            rows.Add(("Occasions", provider.Workspace.Service?.Occasions.ToList() ?? []));
        }
        else
        {
            rows.Add(("Activity", string.IsNullOrEmpty(profile.Category) ? [] : [profile.Category]));
            rows.Add(("Setting", setting));
            rows.Add(("Intensity", []));
        }

        var shown = rows.SelectMany(row => row.Values).ToList();
        var others = profile.Tags.Where(tag => !shown.Contains(tag)).ToList();
        if (others.Count > 0) rows.Add(("Facilities & highlights", others));

        return rows.Select(row => (row.Label,
            row.Values.Count == 0 ? "Not specified by provider" : string.Join(" · ", row.Values))).ToList();
    }

    private static IReadOnlyList<ProviderGuidePlaceDto> PlacesOf(ProviderDto guide) => guide.Workspace.Service?.Places ?? [];

    private static bool SamePlace(string first, string second) =>
        string.Equals(first.Trim(), second.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string FirstText(params string?[] texts) => texts.FirstOrDefault(text => !string.IsNullOrEmpty(text)) ?? "";
}
