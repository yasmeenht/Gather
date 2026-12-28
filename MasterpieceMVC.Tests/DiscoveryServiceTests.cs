using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Tests;

/// <summary>Which places the homepage shows in its Discover row.</summary>
public class DiscoveryServiceTests
{
    private static ProviderCardDto Place(string name, string type, string? photo, bool destination = false) =>
        new(name, type, name, "Amman", null, null, null, destination, [], photo, null, null);

    [Fact]
    public void FeaturedPlacesComeFirstAndNoPhotoAppearsTwice()
    {
        var chosen = DiscoveryService.Choose(
        [
            Place("Another café", "restaurant", "a.jpg"), Place("Same photo", "restaurant", "a.jpg"), Place("No photo", "restaurant", null),
            Place("Jerash Ruins", "activity", "j.jpg", true), Place("Sufra Terrace", "restaurant", "s.jpg")
        ]);

        Assert.Equal(["Sufra Terrace", "Jerash Ruins", "Another café"], chosen.Select(card => card.Name));
    }

    [Fact]
    public void WithoutTheFeaturedPlacesTheRowIsStillMixedAndFull()
    {
        var all = new[] { "restaurant", "activity", "guide", "events" }
            .SelectMany(type => Enumerable.Range(0, 10).Select(i => Place($"{type} {i}", type, $"{type}{i}.jpg"))).ToList();

        var chosen = DiscoveryService.Choose(all);

        Assert.Equal(DiscoveryService.HomeCards, chosen.Count);
        Assert.All(chosen.GroupBy(card => card.Type), kind => Assert.Equal(3, kind.Count()));
    }
}
