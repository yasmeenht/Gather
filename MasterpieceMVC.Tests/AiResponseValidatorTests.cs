using MasterpieceMVC.Services.Ai;

namespace MasterpieceMVC.Tests;

/// <summary>Exercise 10: fixed fake replies, one broken rule each. The validator never throws.</summary>
public class AiResponseValidatorTests
{
    // The room's maximums after the wishes (step 3): the normal ones, total 95.
    private static readonly Dictionary<string, int> Room = new()
    {
        ["dates"] = 20, ["hours"] = 20, ["budget"] = 15, ["city"] = 15, ["interests"] = 15, ["setting"] = 10
    };

    // The 8 candidates we sent (their ids).
    private static readonly int[] Sent = [41, 42, 43, 44, 45, 46, 47, 48];

    // A good reply: interests 15 → 20 and setting 10 → 5, each with a reason, still 95.
    // The AI also sends a "total" of 99 for the first pick. We ignore it.
    private const string Good = """
    {
      "maxima": { "dates": 20, "hours": 20, "budget": 15, "city": 15, "interests": 20, "setting": 5 },
      "maximaReasons": { "interests": "The places differ most in cuisine.", "setting": "All 8 places are indoor." },
      "picks": [
        { "candidateId": 43, "parts": { "dates": 20, "hours": 20, "budget": 12, "city": 15, "interests": 18, "setting": 5 },
          "reasons": ["Everyone is free Friday 7 PM", "Has a vegetarian menu"], "total": 99 },
        { "candidateId": 41, "parts": { "dates": 20, "hours": 14, "budget": 15, "city": 15, "interests": 10, "setting": 5 },
          "reasons": ["Cheapest of the eight"] },
        { "candidateId": 47, "parts": { "dates": 20, "hours": 20, "budget": 6, "city": 15, "interests": 12, "setting": 0 },
          "reasons": ["Open late"] }
      ]
    }
    """;

    private static AiCheck Check(string reply, IReadOnlyCollection<int>? sent = null, Dictionary<string, int>? room = null) =>
        AiResponseValidator.Validate(reply, sent ?? Sent, room ?? Room);

    // Changes one piece of the good reply. Fails loudly if the piece isn't there exactly once.
    private static string Good_With(string find, string replace)
    {
        Assert.Single(Good.Split(find)[1..]);
        return Good.Replace(find, replace);
    }

    [Fact]
    public void GoodReply_IsAccepted_AndOurTotalWins()
    {
        var result = Check(Good);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(new[] { 43, 41, 47 }, result.Ranking!.Picks.Select(p => p.CandidateId));
        Assert.Equal(95, result.Ranking.Picks[0].Total);          // 5 + 20 + 20 + 12 + 15 + 18 + 5, not the AI's 99
        Assert.Equal(5, result.Ranking.Maxima["setting"]);
        Assert.Equal(2, result.Ranking.MaximaReasons.Count);       // only the two parts that moved
    }

    [Theory]
    [InlineData("Sorry, I can't help with that.")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("[1, 2, 3]")]
    [InlineData("{ \"maxima\": ")]
    [InlineData("{\"maxima\":{\"\\uD800\":20}}")]
    [InlineData("{\"maxima\":{\"dates\":-2147483628}}")]
    [InlineData("{\"maxima\":{\"\uD800\":20}}")] // a raw half-emoji, not escaped
    public void NotJson_Fails_WithoutThrowing(string? reply)
    {
        var result = Check(reply!);

        Assert.False(result.Ok);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void UnknownId_Fails()
    {
        var result = Check(Good_With("\"candidateId\": 47", "\"candidateId\": 77"));

        Assert.False(result.Ok);
        Assert.Contains("77", result.Error);
    }

    [Fact]
    public void SameIdTwice_Fails()
    {
        var result = Check(Good_With("\"candidateId\": 47", "\"candidateId\": 43"));

        Assert.Contains("twice", result.Error);
    }

    [Fact]
    public void PartOverItsNewMaximum_Fails()
    {
        // interests' maximum is now 20, so 21 is too much.
        var result = Check(Good_With("\"interests\": 18", "\"interests\": 21"));

        Assert.Contains("interests", result.Error);
        Assert.Contains("0–20", result.Error);
    }

    [Fact]
    public void MissingPart_Fails()
    {
        var result = Check(Good_With("\"budget\": 15, \"city\": 15, \"interests\": 10", "\"budget\": 15, \"interests\": 10"));

        Assert.Contains("city", result.Error);
    }

    [Fact]
    public void FractionInsteadOfAWholeNumber_Fails()
    {
        var result = Check(Good_With("\"budget\": 12,", "\"budget\": 12.5,"));

        Assert.Contains("whole", result.Error);
    }

    [Fact]
    public void MaximumMovedMoreThanFive_Fails()
    {
        var result = Check(Good_With("\"interests\": 20, \"setting\": 5", "\"interests\": 22, \"setting\": 3"));

        Assert.Contains("moved more than 5", result.Error);
    }

    [Fact]
    public void MaximumChangedWithoutAReason_Fails()
    {
        var result = Check(Good_With(", \"setting\": \"All 8 places are indoor.\"", ""));

        Assert.Contains("No reason for changing setting", result.Error);
    }

    [Fact]
    public void MaximaThatDoNotAddUpTo95_Fail()
    {
        var reply = Good_With("\"maxima\": { \"dates\": 20", "\"maxima\": { \"dates\": 21")
            .Replace("\"maximaReasons\": {", "\"maximaReasons\": { \"dates\": \"Dates differ.\",");

        Assert.Contains("not 95", Check(reply).Error);
    }

    [Fact]
    public void FewerCandidates_MeansFewerPicks()
    {
        // Only two places were sent, so exactly two picks are expected. Three is wrong.
        var result = Check(Good, sent: [43, 41]);

        Assert.Contains("Expected 2 picks, got 3", result.Error);
    }

    [Fact]
    public void UnknownPartInMaxima_Fails()
    {
        var result = Check(Good_With("\"maxima\": {", "\"maxima\": { \"weather\": 0,"));

        Assert.Contains("Unknown part \"weather\"", result.Error);
    }

    [Fact]
    public void MaximumBelowFive_Fails_EvenWithinTheFiveMove()
    {
        // This room already has setting at 5, so 0 is only a move of 5 but is below the floor.
        var room = new Dictionary<string, int>(Room) { ["interests"] = 20, ["setting"] = 5 };
        var reply = Good_With("\"interests\": 20, \"setting\": 5", "\"interests\": 25, \"setting\": 0");

        Assert.Contains("outside 5–35", Check(reply, room: room).Error);
    }

    [Fact]
    public void MissingPicks_Fails()
    {
        var result = Check(Good_With("\"picks\":", "\"choices\":"));

        Assert.Equal("picks is missing.", result.Error);
    }

    [Fact]
    public void PickWithoutReasons_Fails()
    {
        var result = Check(Good_With("\"reasons\": [\"Open late\"]", "\"reasons\": []"));

        Assert.Contains("1–3 short reasons", result.Error);
    }

    [Fact]
    public void PrivateTextInAMaximumReason_Fails()
    {
        var reply = """
            {"maxima":{"dates":25,"hours":15,"budget":15,"city":15,"interests":15,"setting":10},
             "maximaReasons":{"dates":"Lina said email her at lina@example.test","hours":"Fewer evening slots"},
             "picks":[{"candidateId":1,"parts":{"dates":1,"hours":1,"budget":1,"city":1,"interests":1,"setting":1},"reasons":["Fine."]}]}
            """;
        var check = AiResponseValidator.Validate(reply, [1], new Dictionary<string, int>
            { ["dates"] = 20, ["hours"] = 20, ["budget"] = 15, ["city"] = 15, ["interests"] = 15, ["setting"] = 10 });
        Assert.False(check.Ok);
        Assert.Equal("No reason for changing dates.", check.Error);
    }

    [Theory]
    [InlineData("Close to the city centre", true)]
    [InlineData("Email lina@example.test", false)]
    [InlineData("member id 42 liked it", false)]
    [InlineData("", false)]
    public void IsSafeText_ChecksPrivateDetails(string text, bool safe) =>
        Assert.Equal(safe, AiResponseValidator.IsSafeText(text));
}
