using MasterpieceMVC.Models.ViewModels.Shared;

namespace MasterpieceMVC.Models.ViewModels.Home;

/// <summary>The place cards of the public pages. Look = the colours and drawing behind the photos.</summary>
public class DiscoveryViewModel
{
    public required List<DiscoveryCard> Cards { get; init; }
    public required PhotoViewModel Look { get; init; }

    /// <summary>The cards on "New to town" are wider and show no category.</summary>
    public bool OnTownPage { get; init; }
}

/// <summary>Category: Food, Outdoors, Culture, Activities or Meet. PlanType: what "Plan it with friends" starts.</summary>
public record DiscoveryCard(string Id, string Name, string Category, string Location, string? Price, string? PhotoUrl, string DetailsLabel, string PlanType);
