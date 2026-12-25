using MasterpieceMVC.Services.Matching;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Scoring version 2: one value per member, 70% average and 30% the least satisfied member.</summary>
public class GroupScorerTests
{
    private static Trait Outdoor => new("setting", "Outdoor");
    private static Trait Style(string name) => new("style", name);
    private static Trait Theme(string name) => new("theme", name);

    private static MemberWants Wants(Trait[]? want = null, Trait[]? avoid = null, string[]? matters = null, decimal budget = 20, string? area = null) =>
        new(budget, [], [], area, Wants: want ?? [], Avoids: avoid ?? [], Matters: matters ?? []);

    private static GroupFacts Group(params MemberWants[] members) => new(Day, Day, "Amman", members.Min(m => m.Budget),
        members.Select(_ => (IReadOnlyList<FreeSlot>)[new FreeSlot(Day, 10, 22)]).ToList(), members);

    private static CandidateFacts Option(decimal price, params string[] tags) => new("Amman", price, Day, new(12, 0), 120, tags.Contains("Outdoor"), tags);

    [Fact]
    public void NoWishesMeansOnlyThePriceDecides()
    {
        // Free: 5 + 25 + 15 + 40 + 15 = 100. At the budget the price earns 40% of 25.
        var free = GroupScorer.Score(Group(Wants(), Wants()), Option(0));
        Assert.Equal(100, free.Score);
        var full = GroupScorer.Score(Group(Wants(), Wants()), Option(20));
        Assert.Equal((85, 10), (full.Score, full.Parts["budget"]));
    }

    [Fact]
    public void ScoreIsSeventyPercentAverageAndThirtyPercentLowest()
    {
        // One member gets everything (1). The other wants Creative and gets it nowhere: 1 - 40/95.
        var score = GroupScorer.Score(Group(Wants(), Wants([Style("Creative")])), Option(0, "Indoor"));
        var low = 1 - 40 / 95.0;
        Assert.Equal(5 + 95 * (0.7 * (1 + low) / 2 + 0.3 * low), score.Exact!.Value, 9);
        Assert.Equal(74, score.Score);
        Assert.Equal(score.Score, score.Parts.Values.Sum());
    }

    [Fact]
    public void TenWishesDoNotWeighMoreThanOne()
    {
        // A wants one thing, B wants ten. Place 1 gives only A's wish, place 2 only B's wishes.
        var many = new[] { "Competitive", "Teamwork", "Learning", "Beginner friendly", "Family friendly" }.Select(Style)
            .Concat([new("intensity", "Chill"), new("atmosphere", "Lively"), new("activity", "Bowling"), new("activity", "Padel"), new("intensity", "Moderate")]).ToArray();
        var group = Group(Wants([Style("Creative")]), Wants(many));
        var first = GroupScorer.Score(group, Option(5, "Creative"));
        var second = GroupScorer.Score(group, Option(5, [.. many.Select(trait => trait.Name)]));
        Assert.Equal(first.Exact!.Value, second.Exact!.Value, 9);
    }

    [Fact]
    public void SayingTheSameThingTwiceChangesNothing()
    {
        var once = GroupScorer.Score(Group(Wants([Style("Creative"), Style("Learning")])), Option(5, "Creative"));
        var asList = Wants([Style("Creative"), Style("Creative"), Style("Learning")]);
        // CandidateService already joins an answer and a wish. This is the shape it gives the scorer.
        var twice = GroupScorer.Score(Group(asList with { Wants = asList.Wants!.Distinct().ToList() }), Option(5, "Creative"));
        Assert.Equal(once.Exact, twice.Exact);
    }

    [Fact]
    public void OneMatchDoesNotHideTheOtherMissedWishes()
    {
        var member = Wants([Theme("History"), Theme("Nature"), Theme("Food")]);
        var one = GroupScorer.InterestsFit(member, Option(0, "History"));
        var two = GroupScorer.InterestsFit(member, Option(0, "History", "Nature"));
        var all = GroupScorer.InterestsFit(member, Option(0, "History", "Nature", "Food"));
        Assert.Equal(0, GroupScorer.InterestsFit(member, Option(0, "Landmarks")));
        Assert.True(0.5 < one && one < two && two < all);
        Assert.Equal(1, all);
        // Nobody eats Italian and grill at one table: for food one match is enough.
        Assert.Equal(1, GroupScorer.InterestsFit(Wants([new("cuisine", "Grill"), new("cuisine", "Italian")]), Option(0, "Grill")));
    }

    [Fact]
    public void AvoidLowersTheValueAndNeverRemovesThePlace()
    {
        var member = Wants([Style("Competitive")], [new("intensity", "Intense")]);
        Assert.Equal(1, GroupScorer.InterestsFit(member, Option(0, "Competitive", "Chill")));
        Assert.Equal(0.5, GroupScorer.InterestsFit(member, Option(0, "Competitive", "Intense")));
        Assert.True(GroupScorer.Score(Group(member), Option(0, "Competitive", "Intense")).Score > 60);
    }

    [Theory]
    [InlineData("want", "Outdoor", 1)]
    [InlineData("want", "Indoor", 0)]
    [InlineData("want", "", 0)]              // not stated is not a match
    [InlineData("avoid", "Outdoor", 0)]
    [InlineData("avoid", "Indoor", 1)]
    [InlineData("avoid", "Indoor,Outdoor", 1)]
    [InlineData("avoid", "", 0.5)]
    [InlineData("none", "", 1)]
    public void SettingFollowsWhatThePlaceStates(string wish, string tags, double expected)
    {
        var member = wish switch { "want" => Wants([Outdoor]), "avoid" => Wants(avoid: [Outdoor]), _ => Wants() };
        Assert.Equal(expected, GroupScorer.SettingFit(member, Option(0, tags.Split(',', StringSplitOptions.RemoveEmptyEntries))));
    }

    [Fact]
    public void PriorityMovesOnlyThatMembersOwnWeights()
    {
        Assert.Equal(1, GroupScorer.WeightsOf(Wants(matters: ["budget"])).Values.Sum(), 9);
        Assert.Equal(1, GroupScorer.WeightsOf(Wants(matters: ["budget", "city", "interests", "setting"])).Values.Sum(), 9);
        Assert.Equal(45 / 115.0, GroupScorer.WeightsOf(Wants(matters: ["budget"]))["budget"], 9);

        // The other member's value is exactly the same, whatever this member calls important.
        var other = Wants([Style("Creative")]);
        var option = Option(15, "Outdoor");
        Assert.Equal(GroupScorer.Members(Group(Wants(), other), option)[1].Value,
            GroupScorer.Members(Group(Wants(matters: ["budget", "setting"]), other), option)[1].Value);
    }

    [Fact]
    public void FairnessPrefersAPlaceThatLeavesNobodyOut()
    {
        // Two members love A and the third gets nothing there. B gives everybody most of what they want.
        Candidate Place(int id, string name, params string[] tags) => new(id, null, null, name, null, Option(10, tags), "Activity", null);
        var group = Group(Wants([Style("Competitive"), Style("Teamwork")]), Wants([Style("Competitive"), Style("Teamwork")]),
            Wants([Style("Creative")], [Style("Competitive")]));
        var picks = OptionRanking.Rank(group, [Place(1, "A", "Competitive", "Teamwork"), Place(2, "B", "Teamwork", "Creative")]).Picks;
        Assert.Equal([2, 1], picks.Select(pick => pick.Candidate.PartnerId!.Value));
    }

    [Fact]
    public void PointsAlwaysAddUpToTheScore()
    {
        var random = new Random(5);
        var traits = WishCatalogue.All("activity").ToArray();
        Trait[] Some(int most) => random.GetItems(traits, random.Next(most)).Distinct().ToArray();
        for (var i = 0; i < 300; i++)
        {
            var members = Enumerable.Range(0, random.Next(1, 9)).Select(_ => Wants(Some(8), Some(4),
                random.GetItems(["budget", "city", "interests", "setting"], random.Next(3)), random.Next(5, 60), random.Next(2) == 0 ? "Abdoun" : null)).ToArray();
            var score = GroupScorer.Score(Group(members), Option(random.Next(0, 6), [.. Some(8).Select(trait => trait.Name)]));
            Assert.InRange(score.Score, 5, 100);
            Assert.Equal(score.Score, score.Parts.Values.Sum());
            Assert.Equal(score.Exact!.Value, score.Score, 0.51);
        }
    }
}
