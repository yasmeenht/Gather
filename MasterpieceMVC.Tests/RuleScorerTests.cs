using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Tests;

/// <summary>Exercise 7: a perfect candidate scores 100, and each check costs exactly its points.</summary>
public class RuleScorerTests
{
    private static readonly DateOnly Friday = new(2026, 12, 18);

    // Two members, both free on Friday 18:00-23:00; they want Amman, music, outdoors, at most 20 JD.
    private static GroupFacts Group() => new(
        StartDate: new DateOnly(2026, 12, 17),
        EndDate: new DateOnly(2026, 12, 19),
        City: "Amman",
        LowestBudget: 20,
        MemberSlots:
        [
            [new FreeSlot(Friday, 18, 23)],
            [new FreeSlot(Friday, 17, 22), new FreeSlot(Friday.AddDays(1), 10, 14)]
        ],
        Interests: ["Music"],
        Settings: ["Outdoor"]);

    // Friday 19:00 for 2 hours, 15 JD, outdoors in Amman, tagged music: fits everything.
    private static CandidateFacts Perfect() => new(
        City: "Amman",
        PricePerPerson: 15,
        Date: Friday,
        Start: new TimeOnly(19, 0),
        DurationMinutes: 120,
        Outdoor: true,
        Tags: ["Music", "Live"]);

    [Fact]
    public void PerfectCandidate_Scores100()
    {
        var result = RuleScorer.Score(Group(), Perfect());

        Assert.Equal(100, result.Score);
        Assert.Equal(3, result.Reasons.Count);
        Assert.Equal(100, result.Parts.Values.Sum());
    }

    [Fact]
    public void OutsideTheDates_Costs20()
    {
        var candidate = Perfect() with { Date = new DateOnly(2026, 12, 25) };

        var result = RuleScorer.Score(Group(), candidate);

        // Both date and hours fail: a day outside the range is also a day nobody is free.
        Assert.Equal(0, result.Parts["dates"]);
        Assert.Equal("Outside your dates", result.Reasons[0]);
    }

    [Fact]
    public void NoDate_FailsDates()
    {
        var result = RuleScorer.Score(Group(), Perfect() with { Date = null });

        Assert.Equal(0, result.Parts["dates"]);
    }

    [Fact]
    public void OneMemberNotFree_Costs20()
    {
        // Starts 21:00 for 2 hours = ends 23:00; the second member's slot ends at 22:00.
        var result = RuleScorer.Score(Group(), Perfect() with { Start = new TimeOnly(21, 0) });

        Assert.Equal(80, result.Score);
        Assert.Equal(0, result.Parts["hours"]);
        Assert.Equal("Not everyone is free then", result.Reasons[0]);
    }

    [Fact]
    public void StartingBeforeTheSlot_Costs20()
    {
        var result = RuleScorer.Score(Group(), Perfect() with { Start = new TimeOnly(17, 30) });

        Assert.Equal(80, result.Score);
    }

    [Fact]
    public void EndingExactlyAtTheSlotEnd_Fits()
    {
        // 20:00 + 2 hours = 22:00, the second member's last hour.
        var result = RuleScorer.Score(Group(), Perfect() with { Start = new TimeOnly(20, 0) });

        Assert.Equal(100, result.Score);
    }

    [Fact]
    public void OverBudget_Costs15()
    {
        var result = RuleScorer.Score(Group(), Perfect() with { PricePerPerson = 21 });

        Assert.Equal(85, result.Score);
        Assert.Equal(0, result.Parts["budget"]);
    }

    [Fact]
    public void ExactlyTheBudget_Fits()
    {
        var result = RuleScorer.Score(Group(), Perfect() with { PricePerPerson = 20 });

        Assert.Equal(100, result.Score);
    }

    [Fact]
    public void OtherCity_Costs15()
    {
        var result = RuleScorer.Score(Group(), Perfect() with { City = "Irbid" });

        Assert.Equal(85, result.Score);
        Assert.Equal(0, result.Parts["city"]);
    }

    [Fact]
    public void CityIgnoresCase_AndTripsHaveNoCity()
    {
        Assert.Equal(100, RuleScorer.Score(Group(), Perfect() with { City = "AMMAN" }).Score);
        Assert.Equal(100, RuleScorer.Score(Group() with { City = null }, Perfect() with { City = "Petra" }).Score);
    }

    [Fact]
    public void NoWantedInterest_Costs15()
    {
        var result = RuleScorer.Score(Group(), Perfect() with { Tags = ["Food"] });

        Assert.Equal(85, result.Score);
        Assert.Equal(0, result.Parts["interests"]);
    }

    [Fact]
    public void NoInterestsWanted_Passes()
    {
        var result = RuleScorer.Score(Group() with { Interests = [] }, Perfect() with { Tags = ["Food"] });

        Assert.Equal(100, result.Score);
    }

    [Fact]
    public void WrongSetting_Costs10()
    {
        var result = RuleScorer.Score(Group(), Perfect() with { Outdoor = false });

        Assert.Equal(90, result.Score);
        Assert.Equal(0, result.Parts["setting"]);
    }

    [Theory]
    [InlineData("Either")]
    [InlineData("indoor")]
    public void SettingEitherOrMatching_Passes(string setting)
    {
        var result = RuleScorer.Score(Group() with { Settings = [setting] }, Perfect() with { Outdoor = false });

        Assert.Equal(100, result.Score);
    }

    [Fact]
    public void EverythingFails_LeavesTheBase_AndAtMostThreeReasons()
    {
        var candidate = new CandidateFacts("Aqaba", 99, null, null, 60, false, ["Food"]);

        var result = RuleScorer.Score(Group(), candidate);

        Assert.Equal(RuleScorer.Base, result.Score);
        Assert.Equal(3, result.Reasons.Count);
        Assert.Equal(["Outside your dates", "Not everyone is free then", "Over your budget"], result.Reasons);
    }
}
