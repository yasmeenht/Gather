using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>C09: code finds the conflict, the AI may only word it.</summary>
public class CompromiseTests
{
    private static readonly DateOnly Fri = new(2030, 5, 10), Sat = new(2030, 5, 11);

    private static Candidate Place(string name, DateOnly? date, params string[] tags) =>
        new(1, null, null, name, null, new CandidateFacts("Amman", 10, date, null, 120, false, tags), "food", null);

    private static CandidateFunnel Funnel(IReadOnlyList<IReadOnlyList<FreeSlot>> slots, decimal[] budgets, string[] diets,
        IReadOnlyList<Candidate> priced)
    {
        var facts = new GroupFacts(Fri, Sat, "Amman", budgets.Min(), slots,
            budgets.Select(b => new MemberWants(b, [], [])).ToList());
        var group = new GroupContext(1, "restaurant", null, budgets.Length, 120, facts, diets, []);
        var dated = priced.Where(c => c.Facts.Date is not null).ToList();
        var safe = dated.Where(c => diets.All(d => c.Facts.Tags.Contains(d, StringComparer.OrdinalIgnoreCase))).ToList();
        return new CandidateFunnel(new CandidateSet(group, safe, safe.Count == 0 ? "none" : null), priced, dated);
    }

    private static IReadOnlyList<FreeSlot> Free(params DateOnly[] days) => days.Select(d => new FreeSlot(d, 10, 22)).ToList();

    [Fact]
    public void RejectsPrivateContentAfterTheFirstHundredAndFortyCharacters()
    {
        var text = new string('a', 150) + " contact owner@example.test";
        var reply = System.Text.Json.JsonSerializer.Serialize(new
        {
            options = new[] { new { factId = "time", title = "Friday", text } }
        });
        Assert.Null(CompromiseWriter.Accept(reply, [Time]));
    }

    [Fact]
    public void NoSharedTimeDoesNotReportDatesOrMemberCounts()
    {
        var funnel = Funnel([Free(Fri), Free(Fri), Free(Sat)], [10, 10, 10], [], [Place("A", null), Place("B", null)]);
        var time = Assert.Single(ConflictFinder.Find(funnel));
        Assert.Equal("noSharedTime", time.Type);
        Assert.Empty(time.Numbers);
        Assert.DoesNotContain("Friday", time.Text);
        Assert.Null(time.Adds);
    }

    [Fact]
    public void FailedHardFiltersDoNotRevealDietTagsOrBudgets()
    {
        var places = new[] { Place("A", Fri), Place("B", Fri) };
        var advice = Assert.Single(ConflictFinder.Find(Funnel([Free(Fri), Free(Fri)], [13, 27], ["Vegan"], places)));
        Assert.Equal("requirements", advice.Id);
        var json = System.Text.Json.JsonSerializer.Serialize(advice);
        Assert.DoesNotContain("Vegan", json);
        Assert.DoesNotContain("13", json);
        Assert.DoesNotContain("27", json);
    }

    [Fact]
    public void FewerThanThreeOptionsDoesNotExposeTheFilteredPoolSize()
    {
        var few = Assert.Single(ConflictFinder.Find(Funnel([Free(Fri), Free(Fri)], [10, 10], [], [Place("A", Fri), Place("B", Fri)])));
        Assert.Equal("fewCandidates", few.Type);
        Assert.Empty(few.Numbers);
    }

    private static readonly ConflictFact Time = new("time", "noSharedTime", "No day works", "2 of 3 are free on Friday.", [2, 3], 4);

    [Fact]
    public void AiChoosesTheOrderButTheWordsAreOurs()
    {
        var options = CompromiseWriter.Accept("""{"options":[{"factId":"time","title":"Pick Friday","text":"Friday suits 2 of 3 and adds 4 places."}]}""", [Time])!;
        Assert.Equal("No day works", Assert.Single(options).Title);
        Assert.Equal(Time.Text, options[0].Text);
        Assert.Equal(4, options[0].Adds);
    }

    [Theory]
    [InlineData("""{"options":[{"factId":"budget","title":"Raise it","text":"Spend more."}]}""")]                    // unknown factId
    [InlineData("""{"options":[{"factId":"time","title":"Friday","text":"Friday suits 5 of 6."}]}""")]               // invented numbers
    [InlineData("""{"options":[{"factId":"time","title":"A","text":"B"},{"factId":"time","title":"C","text":"D"}]}""")] // duplicate
    [InlineData("""{"options":[]}""")]
    [InlineData("""{"options":[{"factId":"time","title":"Ask Lina","text":"Email lina@example.test"}]}""")]
    public void BadAiRepliesAreRejected(string reply) => Assert.Null(CompromiseWriter.Accept(reply, [Time]));

    [Fact]
    public async Task AiOff_TemplateOptions_NoneWhenNotStuck()
    {
        var writer = new CompromiseWriter(new AiTextClient(new AiChatClient(new HttpClient()),
            Microsoft.Extensions.Options.Options.Create(new AiOptions { Enabled = false })));
        var dto = await writer.WriteAsync([Time], default);
        Assert.Equal("template", dto.Source);
        Assert.Equal("No day works", Assert.Single(dto.Options).Title);
        Assert.Equal("none", (await writer.WriteAsync([], default)).Source);
    }

    [Fact]
    public async Task OnlyTheManagerGetsOptions_AndNoAnswerChanges()
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member);
        var before = s.Db.Preferences.Select(p => new { p.Id, p.Budget, p.SubmittedAt }).ToList();
        var service = new CompromiseService(s.Rooms, new CandidateService(s.Db), new CompromiseWriter(
            new AiTextClient(new AiChatClient(new HttpClient()), Microsoft.Extensions.Options.Options.Create(new AiOptions()))));

        Assert.Equal(CompromiseService.Access.Forbidden, (await service.ForManagerAsync(s.Room.Id, Member)).Access);
        Assert.Equal(CompromiseService.Access.NotFound, (await service.ForManagerAsync(s.Room.Id, 999)).Access);
        var (access, result) = await service.ForManagerAsync(s.Room.Id, Manager);
        Assert.Equal(CompromiseService.Access.Ok, access);
        Assert.NotEqual("ai", result!.Source);
        Assert.Equal(before, s.Db.Preferences.Select(p => new { p.Id, p.Budget, p.SubmittedAt }).ToList());
    }
}
