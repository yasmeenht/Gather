using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Tests;

/// <summary>Q10: only real tags, keyword fallback, best matches first.</summary>
public class DescribeSearchTests
{
    private static readonly string[] Allowed = ["Rooftop", "Quiet", "Vegan", "Outdoor"];

    [Fact]
    public void AiTagsMustBeReal() =>
        Assert.Equal(["Rooftop", "Quiet"], DescribeSearch.Accept("""{"tags":["rooftop","quiet","Birthday party","Rooftop"]}""", Allowed));

    [Fact]
    public void KeywordFallbackMatchesWholeWords() =>
        Assert.Equal(["Quiet", "Rooftop"], DescribeSearch.Keywords("quiet ROOFTOP for a birthday, outdoorsy", Allowed).Order());

    [Fact]
    public void MostMatchesFirst_NoMatchLeftOut()
    {
        var results = DescribeSearch.Rank([
            ("partner-1", "Sky", "Abdoun", ["Rooftop", "Quiet"]),
            ("partner-2", "Garden", "Weibdeh", ["Outdoor"]),
            ("place-3", "Loft", null, ["Rooftop"])
        ], ["Rooftop", "Quiet"]);
        Assert.Equal(["partner-1", "place-3"], results.Select(r => r.Id));
        Assert.Equal(["Rooftop", "Quiet"], results[0].Matched);
    }
}
