using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using Microsoft.Extensions.Options;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Q4: deterministic member fit, "always compromising" flag, manager only, no names.</summary>
public class FairnessTests
{
    private static readonly DateOnly Fri = new(2030, 5, 10);

    private static GroupFacts Group(params MemberWants[] members) =>
        new(Fri, Fri, "Amman", members.Min(m => m.Budget), members.Select(_ => (IReadOnlyList<FreeSlot>)[new FreeSlot(Fri, 10, 22)]).ToList(), members);

    private static CandidateFacts Option(decimal price, bool outdoor, params string[] tags) =>
        new("Amman", price, Fri, new TimeOnly(19, 0), 120, outdoor, tags);

    [Fact]
    public void FitCountsFourChecks()
    {
        var group = Group(new MemberWants(10, ["Grill"], ["Outdoor"]));
        Assert.Equal(100, FairnessCalculator.MemberFit(0, group, Option(8, true, "Grill")));
        Assert.Equal(50, FairnessCalculator.MemberFit(0, group, Option(12, false, "Grill")));    // over budget, wrong setting
    }

    [Fact]
    public void SameLowMemberOnEveryOptionIsFlagged()
    {
        var group = Group(new MemberWants(20, ["Grill"], ["Indoor"]), new MemberWants(5, ["Sushi"], ["Outdoor"]));
        var (options, always) = FairnessCalculator.Measure(group, [Option(10, false, "Grill"), Option(12, false, "Grill")]);
        Assert.True(always);
        Assert.All(options, o => Assert.Equal(25, o.Lowest));

        var (_, mixed) = FairnessCalculator.Measure(group, [Option(10, false, "Grill"), Option(4, true, "Sushi")]);
        Assert.False(mixed);
    }
}
