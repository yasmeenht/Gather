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

    [Fact]
    public async Task OnlyTheManager_NoNamesInTheAnswer()
    {
        using var s = new PlanningScenario(pending: true);
        await s.SubmitAsync(Manager, Member);
        await s.As(Manager).ContinueWithoutPending(s.Room.Id, default);
        await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new GenerateRecommendationsRequest(Generate: true));
        var service = new FairnessService(s.Db, s.Rooms, new CandidateService(s.Db),
            new AiTextClient(new AiChatClient(new HttpClient()), Options.Create(new AiOptions())));

        Assert.Equal(CompromiseService.Access.Forbidden, (await service.ForManagerAsync(s.Room.Id, Member)).Access);
        Assert.Equal(CompromiseService.Access.NotFound, (await service.ForManagerAsync(s.Room.Id, 999)).Access);
        var (_, result) = await service.ForManagerAsync(s.Room.Id, Manager);
        Assert.NotEmpty(result!.Options);
        Assert.Equal("template", result.Source);
        Assert.DoesNotContain("Member", result.Sentence);
    }

    [Theory]
    [InlineData("""{"sentence":"2 of you lose out."}""")]
    [InlineData("""{"sentence":"Ask lina@example.test"}""")]
    public void BadSentencesAreRejected(string reply) => Assert.Null(FairnessService.Accept(reply));
}
