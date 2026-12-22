using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Tests;

/// <summary>Batch 11 (M1): a room set in a city is only offered places in that city.</summary>
public class Batch11CityTests
{
    private static Candidate At(string name, string city) =>
        new(1, null, null, name, null,
            new CandidateFacts(city, 10, new DateOnly(2030, 5, 10), new TimeOnly(19, 0), 120, false, []), "Restaurant", null);

    private static readonly Candidate[] Mixed = [At("Umm Qais", "Irbid"), At("Nour", "Amman"), At("Hashem", " amman ")];

    [Theory]
    [InlineData("restaurant")]
    [InlineData("activity")]
    public void RestaurantsAndActivitiesStayInTheRoomCity(string kind)
    {
        Assert.Equal(["Umm Qais"], CandidateService.KeepRoomCity("Irbid", kind, Mixed).Select(c => c.Title));
        Assert.Equal(["Nour", "Hashem"], CandidateService.KeepRoomCity("AMMAN", kind, Mixed).Select(c => c.Title));
        Assert.Empty(CandidateService.KeepRoomCity("Aqaba", kind, Mixed));
    }

    [Fact]
    public void TripsAndRoomsWithoutACityAreUnchanged()
    {
        Assert.Equal(3, CandidateService.KeepRoomCity("Irbid", "destination", Mixed).Count);
        Assert.Equal(3, CandidateService.KeepRoomCity(null, "restaurant", Mixed).Count);
        Assert.Equal(3, CandidateService.KeepRoomCity("  ", "activity", Mixed).Count);
    }
}

/// <summary>Batch 11: demo menus follow each restaurant's own stated range, so options don't all cost the same.</summary>
public class Batch11DemoPriceTests
{
    [Theory]
    [InlineData("12–20 JD pp", 16)]
    [InlineData("8–14 JD pp", 11)]
    [InlineData("15-25 JD pp", 20)]
    [InlineData("About 9 JD", 9)]
    public void MenuAverageMovesToTheMiddleOfTheStatedRange(string stated, decimal middle) =>
        Assert.Equal(middle, Math.Round(MasterpieceMVC.Data.Seeding.DemoProviderImporter.MenuScale(stated, 5.93m) * 5.93m, 2));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Free entry")]
    public void NoStatedRangeKeepsTemplatePrices(string? stated) =>
        Assert.Equal(1, MasterpieceMVC.Data.Seeding.DemoProviderImporter.MenuScale(stated, 5.93m));
}

public class Batch11CategoryTests
{
    [Theory]
    [InlineData("Levantine · Restaurant", "Restaurant", "Levantine · Restaurant")]
    [InlineData("Restaurant", "Restaurant", "Restaurant")]
    [InlineData("restaurant", "Restaurant", "restaurant")]
    [InlineData("Café · Small plates", "Restaurant", "Café · Small plates · Restaurant")]
    [InlineData("", "Destination", "Destination")]
    [InlineData(null, "Activity", "Activity")]
    public void KindIsShownOnce(string? category, string kind, string expected) =>
        Assert.Equal(expected, MasterpieceMVC.Services.Matching.RecommendationService.CategoryLabel(category, kind));
}
