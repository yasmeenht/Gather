using System.Text.RegularExpressions;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Tours;

namespace MasterpieceMVC.Services.Matching;

/// <summary>
/// What a group may read about its options. Scores, budgets and starting points stay private, because in a small
/// group they would give away someone's answers. So the pages compare only price, time, place and rating.
/// </summary>
public static class OptionFacts
{
    /// <summary>"Best match", "2nd match", "3rd match": the saved order, without a score.</summary>
    public static string Place(int index) => index switch
    {
        0 => "Best match",
        1 => "2nd match",
        2 => "3rd match",
        _ => $"#{index + 1}"
    };

    /// <summary>Short reasons for a card: first what was saved about the match, then facts from the saved options.</summary>
    public static List<string> Reasons(string roomCity, RecommendationItemDto item, IReadOnlyList<RecommendationItemDto> options)
    {
        // The last saved reason says that the price changed; the price note already shows that with the amount.
        var lines = (item.PriceChanged ? item.Why.SkipLast(1) : item.Why).ToList();

        // Available is true only when every hard rule has just been checked again.
        if (item.Available == true)
        {
            if (lines.Count == 0) lines.Add("Fits a time when everyone is free");
            lines.Add("Fits everyone’s price limit");
        }
        if (roomCity != "" && string.Equals(item.City?.Trim(), roomCity.Trim(), StringComparison.OrdinalIgnoreCase))
            lines.Add($"In {roomCity}, as planned");

        // Compare prices only when none of them changed, so the numbers mean the same thing.
        var comparable = options.Count > 1 && options.All(option => !option.PriceChanged && option.EstimatedSpend is not null);
        if (comparable && options.Count(option => option.EstimatedSpend <= item.EstimatedSpend) == 1)
            lines.Add("The lowest price of these options");
        return lines;
    }

    /// <summary>A reason that speaks against a place gets a cross instead of a tick (texts from RuleScorer).</summary>
    public static bool IsAgainst(string reason) => Regex.IsMatch(reason,
        "^(Over|Outside|Not|Does not|In another|City unknown)\\b|above|shortens|further|Misses|Limited|Sits|Closes",
        RegexOptions.IgnoreCase);

    /// <summary>The comparison table of the top 3 page and of a tie. Rows without any value are left out.</summary>
    public static List<OptionFactRow> Table(IReadOnlyList<RecommendationItemDto> options)
    {
        var rows = new List<OptionFactRow>
        {
            new("Price", options.Select(Price).ToList()),
            new("Offer", options.Select(item => item.Offer is { } offer ? $"{offer.Title}, {offer.Percent}% off" : "").ToList()),
            new("When", options.Select(item => item.Hours).ToList()),
            new("How long", options.Select(item => Duration(item.DurationMinutes)).ToList()),
            new("Where", options.Select(Where).ToList()),
            new("Rating", options.Select(item => item.Rating is null ? "" : $"{PageText.Number(item.Rating.Value)} ({item.Reviews} reviews)").ToList())
        };
        // What each place says about itself. A gap is worth reading too, so it says "Not stated" when another place does state it.
        foreach (var label in options.SelectMany(item => item.Stated ?? []).Select(fact => fact.Label).Distinct())
        {
            var values = options.Select(item => item.Stated?.FirstOrDefault(fact => fact.Label == label)?.Value).ToList();
            if (label == StepFreeLabel || values.Any(value => value is not null))
                rows.Add(new OptionFactRow(label, values.Select(value => value ?? "Not stated").ToList()));
        }
        return rows.Where(row => row.Values.Any(value => !string.IsNullOrEmpty(value))).ToList();
    }

    private const string StepFreeLabel = "Step-free access";

    /// <summary>The attributes a place states, in words. It never depends on what the members asked for.</summary>
    public static List<StatedFactDto> Stated(string gatherType, IReadOnlyCollection<string> tags)
    {
        var names = tags.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var facts = WishCatalogue.For(gatherType).Where(group => group.Kind is not ("cuisine" or "activity" or "theme")).Select(group =>
        {
            var stated = group.Names.Where(names.Contains).ToList();
            return new StatedFactDto(group.Title, stated.Count == 0 ? null : string.Join(", ", stated));
        }).ToList();
        if (WishCatalogue.For(gatherType).Count > 0)
            facts.Add(new StatedFactDto(StepFreeLabel, names.Contains(WishCatalogue.StepFree) ? "Yes" : names.Contains(WishCatalogue.Stairs) ? "No, it has stairs" : null));
        return facts;
    }

    /// <summary>The same for an activity, with its minimum age. 0 in the database means the provider gave none.</summary>
    public static List<StatedFactDto> StatedByActivity(IReadOnlyCollection<string> words, byte minAge) =>
        [.. Stated("activity", words), new StatedFactDto("Minimum age", minAge == 0 ? null : $"{minAge} and over")];

    /// <summary>The same for a guided tour, with the person who leads it.</summary>
    public static List<StatedFactDto> StatedByTour(TourFacts tour) =>
    [
        new("Guide", tour.Guide), new("Languages", tour.Languages.Count == 0 ? null : string.Join(", ", tour.Languages)),
        new("Places", tour.Route), new("Entry fees", tour.EntryIncluded || tour.Price is { Entry: > 0 } ? "In the price" : tour.Price is null ? null : "Free entry"),
        new("Transport", tour.TransportText), .. Stated("tourism", tour.Tags.ToList())
    ];

    /// <summary>The same for a destination the group visits alone.</summary>
    public static List<StatedFactDto> StatedByPlace(IReadOnlyCollection<string> tags, string? hours) =>
        [new("Guide", "No guide"), new("Opening hours", hours), .. Stated("tourism", tags)];

    private static string Price(RecommendationItemDto item) =>
        item.PriceChanged ? PageText.Money(item.CurrentPricePerPerson) + " per person now" : item.Price;

    private static string Duration(int? minutes)
    {
        if (minutes is null or 0) return "";
        if (minutes < 60) return $"{minutes} min";
        var rest = minutes % 60;
        return $"{minutes / 60} h" + (rest == 0 ? "" : $" {rest} min");
    }

    /// <summary>The city, unless the area already names it.</summary>
    public static string CityOutsideArea(RecommendationItemDto item)
    {
        var city = (item.City ?? "").Trim();
        return item.Area.Contains(city, StringComparison.OrdinalIgnoreCase) ? "" : city;
    }

    /// <summary>"Rainbow Street · Amman"</summary>
    public static string Where(RecommendationItemDto item) =>
        string.Join(" · ", new[] { item.Area.Trim(), CityOutsideArea(item) }.Where(text => text != ""));

    /// <summary>"Levantine · Restaurant · restaurant" becomes "Levantine · Restaurant".</summary>
    public static string Category(RecommendationItemDto item) =>
        string.Join(" · ", item.Cat.Split('·', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase));
}

public record OptionFactRow(string Label, List<string> Values);
