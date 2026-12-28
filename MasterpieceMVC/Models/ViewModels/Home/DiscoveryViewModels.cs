using MasterpieceMVC.Models.ViewModels.Shared;

namespace MasterpieceMVC.Models.ViewModels.Home;

/// <summary>The place cards of the public pages. Look = the colours and drawing behind the photos.</summary>
public class DiscoveryViewModel
{
    public required List<DiscoveryCard> Cards { get; init; }
    public required PhotoViewModel Look { get; init; }
}

/// <summary>Category: what it is in a word or two, for example Restaurant, Hiking trail or Destination.</summary>
public record DiscoveryCard(string Id, string Name, string Category, string Location, string? Price, string? PhotoUrl, string DetailsLabel);
