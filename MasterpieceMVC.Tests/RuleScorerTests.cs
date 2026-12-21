using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Tests;

/// <summary>Exercise 7 with partial credit: each check earns points × fit (0 to 1).</summary>
public class RuleScorerTests
{
    private static readonly DateOnly Friday = new(2026, 12, 18);

    // Two members, both free on Friday 18:00-23:00 / 17:00-22:00; Amman, music, outdoors, 20 JD each.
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
        Members: [Wants(20, ["Music"], ["Outdoor"]), Wants(20, ["Music"], ["Outdoor"])]);

    private static MemberWants Wants(decimal budget, string[] interests, string[] settings) => new(budget, interests, settings);

    // Friday 19:00 for 2 hours, free, outdoors in Amman, tagged music: fits everything.
    private static CandidateFacts Perfect() => new(
        City: "Amman",
        PricePerPerson: 0,
        Date: Friday,
        Start: new TimeOnly(19, 0),
        DurationMinutes: 120,
        Outdoor: true,
        Tags: ["Music", "Live"]);

    private static ScoreResult Score(CandidateFacts candidate, GroupFacts? group = null) =>
        RuleScorer.Score(group ?? Group(), candidate);

    [Fact]
    public void PerfectCandidate_Scores100_AndPartsAddUp()
    {
        var result = Score(Perfect());

        Assert.Equal(100, result.Score);
        Assert.Equal(3, result.Reasons.Count);
        Assert.Equal(result.Score, result.Parts.Values.Sum());
    }

    private static Candidate Session(int id, DateOnly day) =>
        new(1, null, id, "Music", null, Perfect() with { Date = day }, "Activity", null);

    [Fact]
    public void DatesRequireEveryMemberToBeFreeEvenInsideTheRoomWindow()
    {
        Assert.Equal(20, Score(Perfect()).Parts["dates"]);
        Assert.Equal(0, Score(Perfect() with { Date = Friday.AddDays(1) }).Parts["dates"]);
        Assert.Equal(0, Score(Perfect() with { Date = Friday.AddDays(-1) }).Parts["dates"]);
    }

    [Fact]
    public void MixedSessions_KeepTheSharedDayEvenWhenTheOtherSessionScoresHigher()
    {
        var unavailable = Session(1, Friday.AddDays(1));
        var available = Session(2, Friday) with
        {
            Facts = Perfect() with { City = "Aqaba", Tags = [], Outdoor = false, Start = new TimeOnly(18, 0), PricePerPerson = 29 }
        };
        Assert.True(Score(unavailable.Facts).Score > Score(available.Facts).Score);

        var picks = CandidateService.BestActivitySessions(Group(), 2,
            [(10, unavailable), (10, available), (11, unavailable)]);

        Assert.Same(available, Assert.Single(picks));
    }

    [Fact]
    public void NoSharedSessions_ReturnsNoCandidates()
    {
        var picks = CandidateService.BestActivitySessions(Group(), 2,
            [(10, Session(1, Friday.AddDays(-1))), (10, Session(2, Friday.AddDays(1)))]);
        Assert.Empty(picks);
    }

    [Fact]
    public void MissingMemberSubmission_BlocksSessions()
    {
        Assert.Empty(CandidateService.BestActivitySessions(Group(), 3, [(10, Session(1, Friday))]));
    }

    [Fact]
    public void OneMember_CanChooseTheirOwnFreeDay()
    {
        var group = Group() with { MemberSlots = [[new FreeSlot(Friday, 18, 23)]] };
        var picks = CandidateService.BestActivitySessions(group, 1, [(10, Session(1, Friday))]);
        Assert.Equal(1, Assert.Single(picks).SessionId);
    }

    // ---------- budget: partial credit ----------

    [Fact]
    public void Cheaper_BeatsPricier_BothInBudget()
    {
        var cheap = Score(Perfect() with { PricePerPerson = 5 });
        var pricey = Score(Perfect() with { PricePerPerson = 18 });

        Assert.True(cheap.Parts["budget"] > pricey.Parts["budget"]);
        Assert.Equal("Within your budget", pricey.Reasons.First(r => r.Contains("budget")));
    }

    [Fact]
    public void ExactlyTheBudget_KeepsTheFloor()
    {
        // 15 points × 0.4 = 6.
        Assert.Equal(6, Score(Perfect() with { PricePerPerson = 20 }).Parts["budget"]);
    }

    [Fact]
    public void OverBudget_StillScores_ButLessThanInBudget()
    {
        var atBudget = Score(Perfect() with { PricePerPerson = 20 });
        var over = Score(Perfect() with { PricePerPerson = 24 });   // 20% over

        Assert.InRange(over.Parts["budget"], 1, atBudget.Parts["budget"] - 1);
        Assert.Equal("Over your budget", over.Reasons[0]);
    }

    [Fact]
    public void FarOverBudget_EarnsNothing()
    {
        Assert.Equal(0, Score(Perfect() with { PricePerPerson = 30 }).Parts["budget"]);   // 50% over
    }

    [Fact]
    public void TheTightestMember_DecidesTheBudget()
    {
        var group = Group() with { Members = [Wants(10, ["Music"], []), Wants(55, ["Music"], [])] };

        // 9 JD is nearly all of the 10 JD budget: low fit, even though it's cheap for the other member.
        Assert.Equal(Score(Perfect() with { PricePerPerson = 9 }, group).Parts["budget"],
                     Score(Perfect() with { PricePerPerson = 9 }, Group() with { Members = [Wants(10, [], [])] }).Parts["budget"]);
    }

    // ---------- hours: share of members ----------

    [Fact]
    public void OneOfTwoMembersNotFree_EarnsHalfTheHours()
    {
        // 21:00 for 2 hours ends 23:00; the second member's slot ends at 22:00.
        var result = Score(Perfect() with { Start = new TimeOnly(21, 0) });

        Assert.Equal(10, result.Parts["hours"]);
        Assert.Equal("Not everyone is free then", result.Reasons[0]);
    }

    [Fact]
    public void EndingExactlyAtTheSlotEnd_Fits()
    {
        Assert.Equal(20, Score(Perfect() with { Start = new TimeOnly(20, 0) }).Parts["hours"]);
    }

    [Fact]
    public void NoDate_FailsDatesAndHours()
    {
        var result = Score(Perfect() with { Date = null });

        Assert.Equal(0, result.Parts["dates"]);
        Assert.Equal(0, result.Parts["hours"]);
    }

    [Fact]
    public void OutsideTheDates_Costs20()
    {
        var result = Score(Perfect() with { Date = new DateOnly(2026, 12, 25) });

        Assert.Equal(0, result.Parts["dates"]);
        Assert.Equal("Outside your dates", result.Reasons[0]);
    }

    // ---------- city ----------

    [Fact]
    public void OtherCity_Costs15()
    {
        Assert.Equal(0, Score(Perfect() with { City = "Irbid" }).Parts["city"]);
    }

    [Fact]
    public void CityIgnoresCase_AndTripsHaveNoCity()
    {
        Assert.Equal(15, Score(Perfect() with { City = "AMMAN" }).Parts["city"]);
        Assert.Equal(15, Score(Perfect() with { City = "Petra" }, Group() with { City = null }).Parts["city"]);
    }

    // ---------- interests: share of members ----------

    [Fact]
    public void MoreMembersMatched_EarnsMore()
    {
        var group = Group() with
        {
            Members = [Wants(20, ["Music"], []), Wants(20, ["Music"], []), Wants(20, ["Food"], [])]
        };

        var two = Score(Perfect() with { Tags = ["Music"] }, group);           // 2 of 3
        var one = Score(Perfect() with { Tags = ["Food"] }, group);            // 1 of 3

        Assert.Equal(10, two.Parts["interests"]);
        Assert.Equal(5, one.Parts["interests"]);
    }

    [Fact]
    public void NoInterestsWanted_IsHappyAnywhere()
    {
        var group = Group() with { Members = [Wants(20, [], ["Outdoor"])] };

        Assert.Equal(15, Score(Perfect() with { Tags = ["Food"] }, group).Parts["interests"]);
    }

    // ---------- setting: share of members ----------

    [Fact]
    public void WrongSettingForEveryone_Costs10()
    {
        Assert.Equal(0, Score(Perfect() with { Outdoor = false }).Parts["setting"]);
    }

    [Fact]
    public void EitherOrMatching_CountsAsHappy()
    {
        var group = Group() with { Members = [Wants(20, ["Music"], ["Either"]), Wants(20, ["Music"], ["indoor"])] };

        Assert.Equal(10, Score(Perfect() with { Outdoor = false }, group).Parts["setting"]);
    }

    [Fact]
    public void HalfTheMembersGetTheirSetting_EarnsHalf()
    {
        var group = Group() with { Members = [Wants(20, ["Music"], ["Outdoor"]), Wants(20, ["Music"], ["Indoor"])] };

        Assert.Equal(5, Score(Perfect(), group).Parts["setting"]);
    }

    // ---------- totals ----------

    [Fact]
    public void EverythingFails_LeavesTheBase_AndAtMostThreeReasons()
    {
        var candidate = new CandidateFacts("Aqaba", 99, null, null, 60, false, ["Food"]);

        var result = Score(candidate);

        Assert.Equal(RuleScorer.Base, result.Score);
        Assert.Equal(["Outside your dates", "Not everyone is free then", "Over your budget"], result.Reasons);
    }

    [Fact]
    public void SimilarPlaces_NoLongerTie()
    {
        // Same day, city and setting; only price and interests differ. The old scorer gave all three 100.
        var group = Group() with { Members = [Wants(20, ["Music"], []), Wants(20, ["Food"], [])] };

        var scores = new[]
        {
            Score(Perfect() with { PricePerPerson = 8, Tags = ["Music", "Food"] }, group).Score,
            Score(Perfect() with { PricePerPerson = 15, Tags = ["Music"] }, group).Score,
            Score(Perfect() with { PricePerPerson = 19, Tags = ["Food"] }, group).Score
        };

        Assert.Equal(3, scores.Distinct().Count());
        Assert.Equal(scores.OrderByDescending(s => s), scores);
    }
}
