using System.Net;
using System.Text.Json;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>A member's text is read before they submit, they correct the result, and only the confirmed attributes count.</summary>
public class WishServiceTests
{
    private const int History = 201, Nature = 202, HardWalk = 203, Competitive = 204, StairsTag = 205, StepFreeTag = 206, Typed = 207;

    private static async Task<PlanningScenario> ScenarioAsync()
    {
        var s = new PlanningScenario();
        s.Db.Tags.AddRange(
            new Tag { Id = History, Kind = "theme", Name = "History", IsSystem = true }, new Tag { Id = Nature, Kind = "theme", Name = "Nature", IsSystem = true },
            new Tag { Id = HardWalk, Kind = "walking", Name = "Hard walk", IsSystem = true }, new Tag { Id = Competitive, Kind = "style", Name = "Competitive", IsSystem = true },
            new Tag { Id = StairsTag, Kind = "access", Name = WishCatalogue.Stairs, IsSystem = true }, new Tag { Id = StepFreeTag, Kind = "access", Name = WishCatalogue.StepFree, IsSystem = true },
            new Tag { Id = Typed, Kind = "theme", Name = "Culture", IsSystem = false });
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        return s;
    }

    private static WishService Service(PlanningScenario s, string? reply)
    {
        var options = Options.Create(new AiOptions { Enabled = reply is not null, Groq = { Endpoint = "https://groq.example.test/v1", ApiKey = "test", Models = ["one"] } });
        return new WishService(s.Db, new WishReader(new AiChatClient(new HttpClient(new Fixed(reply ?? ""))), options), new AiQuota(new MemoryCache(new MemoryCacheOptions())));
    }

    private static MasterpieceMVC.Models.ViewModels.Rooms.PreferencesViewModel Draft(string? text, int[]? want = null, int[]? avoid = null, bool submit = false)
    {
        var model = Answer(submit);
        (model.Wishes, model.WantIds, model.AvoidIds) = (text, [.. want ?? []], [.. avoid ?? []]);
        return model;
    }

    private static async Task SaveAsync(PlanningScenario s, MasterpieceMVC.Models.ViewModels.Rooms.PreferencesViewModel model, int user = Member)
    {
        Assert.Equal(RoomOutcome.Ok, (await s.Preferences.SaveAsync(s.Room.Id, user, model)).Outcome);
        s.Db.ChangeTracker.Clear();
    }

    private static async Task<List<(int Tag, bool Wanted, bool FromText)>> RowsAsync(PlanningScenario s) =>
        (await s.Db.PreferenceWishes.AsNoTracking().OrderBy(w => w.TagId).ToListAsync()).Select(w => (w.TagId, w.Wanted, w.FromText)).ToList();

    [Fact]
    public async Task TheReadingWaitsInTheDraftForTheMember()
    {
        using var s = await ScenarioAsync();
        await SaveAsync(s, Draft("ruins, no long walks", want: [Nature]));
        var service = Service(s, """{"want":["History","Atlantis"],"avoid":["Hard walk"],"matters":["budget"]}""");
        Assert.True(await service.IsUnreadAsync(s.Room.Id, Member, "ruins, no long walks", default));
        Assert.Equal(WishReadingResult.Found, await service.ReadAsync(s.Room.Id, Member, default));
        s.Db.ChangeTracker.Clear();

        Assert.Equal([(History, true, true), (Nature, true, false), (HardWalk, false, true)], await RowsAsync(s));
        var saved = await s.Db.Preferences.AsNoTracking().SingleAsync();
        Assert.Null(saved.SubmittedAt);
        Assert.Equal(["budget"], WishLabels.Priorities(saved.WishFocus));
        Assert.False(await service.IsUnreadAsync(s.Room.Id, Member, " ruins, no long walks ", default));
        Assert.True(await service.IsUnreadAsync(s.Room.Id, Member, "something else", default));

        // The member removes one, moves one and submits. What they decided is what stays.
        await SaveAsync(s, Draft("ruins, no long walks", want: [Nature], avoid: [History], submit: true));
        Assert.Equal([(History, false, false), (Nature, true, false)], await RowsAsync(s));
    }

    [Fact]
    public async Task ANewTextReplacesOnlyWhatTheOldTextSaid()
    {
        using var s = await ScenarioAsync();
        await SaveAsync(s, Draft("ruins", want: [Nature]));
        await Service(s, """{"want":["History"],"avoid":[],"matters":[]}""").ReadAsync(s.Room.Id, Member, default);
        s.Db.ChangeTracker.Clear();
        await SaveAsync(s, Draft("no steep walks", want: [Nature, History]));
        await Service(s, """{"want":[],"avoid":["Hard walk"],"matters":[]}""").ReadAsync(s.Room.Id, Member, default);
        s.Db.ChangeTracker.Clear();
        Assert.Equal([(Nature, true, false), (HardWalk, false, true)], await RowsAsync(s));

        // Deleting the text deletes what came from it, also when the page still sends it.
        await SaveAsync(s, Draft(null, want: [Nature], avoid: [HardWalk]));
        Assert.Equal([(Nature, true, false)], await RowsAsync(s));
    }

    [Fact]
    public async Task WithoutAiTheMemberCanStillContinue()
    {
        using var s = await ScenarioAsync();
        await SaveAsync(s, Draft("ruins"));
        var service = Service(s, null);
        Assert.Equal(WishReadingResult.Unavailable, await service.ReadAsync(s.Room.Id, Member, default));
        s.Db.ChangeTracker.Clear();
        Assert.False(await service.IsUnreadAsync(s.Room.Id, Member, "ruins", default));
        await SaveAsync(s, Draft("ruins", want: [History], submit: true));
        Assert.Equal([(History, true, false)], await RowsAsync(s));
    }

    [Fact]
    public async Task SubmittedAnswersAreNeverRewritten()
    {
        using var s = await ScenarioAsync();
        await SaveAsync(s, Draft("ruins", submit: true));
        Assert.Equal(WishReadingResult.Unavailable, await Service(s, """{"want":["History"],"avoid":[],"matters":[]}""").ReadAsync(s.Room.Id, Member, default));
        Assert.Empty(await RowsAsync(s));
    }

    [Theory]
    [InlineData(Competitive)]     // an activity word in a trip
    [InlineData(StairsTag)]       // access is a need with its own switch
    [InlineData(Typed)]           // typed by a provider
    [InlineData(99999)]
    public async Task OnlyWordsOfThisKindOfGatherAreAccepted(int id)
    {
        using var s = await ScenarioAsync();
        Assert.Equal(RoomOutcome.Invalid, (await s.Preferences.SaveAsync(s.Room.Id, Member, Draft(null, want: [id]))).Outcome);
    }

    [Fact]
    public async Task OnBothSidesAvoidWins()
    {
        using var s = await ScenarioAsync();
        await SaveAsync(s, Draft(null, want: [History, Nature], avoid: [History]));
        Assert.Equal([(History, false, false), (Nature, true, false)], await RowsAsync(s));
    }

    [Fact]
    public async Task ConfirmedWishesDecideTheTopThreeAndStairsAreAMust()
    {
        using var s = await ScenarioAsync();
        s.Db.PlaceTags.AddRange(new PlaceTag { PlaceId = 3, TagId = History }, new PlaceTag { PlaceId = 2, TagId = StairsTag },
            new PlaceTag { PlaceId = 1, TagId = HardWalk });
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        await SaveAsync(s, Draft(null, want: [History], avoid: [HardWalk], submit: true));
        var needs = Draft(null, submit: true);
        needs.NeedsStepFree = true;
        await SaveAsync(s, needs, Third);
        await SaveAsync(s, Draft(null, submit: true), Manager);

        var items = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true))).Payload!.Items;
        Assert.Equal(["Place 3", "Place 1"], items.Select(item => item.Name));
        Assert.Contains(items[0].Stated!, fact => fact is { Label: "Step-free access", Value: null });
        // The saved explanation never holds a wish or a need of a member.
        var saved = await s.Db.Recommendations.AsNoTracking().ToListAsync();
        Assert.All(saved, row => Assert.DoesNotContain("step", row.Scores + row.Reasons, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void EveryCatalogueAttributeHasItsSystemTag()
    {
        // The real model data, as the migrations insert it.
        using var s = new PlanningScenario();
        var model = Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>(s.Db).Model;
        var seeded = model.FindEntityType(typeof(Tag))!.GetSeedData().Select(row => new Trait((string)row["Kind"]!, (string)row["Name"]!)).ToHashSet();
        foreach (var type in new[] { "restaurant", "activity", "tourism" })
            Assert.All(WishCatalogue.All(type), trait => Assert.Contains(trait, seeded));
        Assert.Contains(new Trait(WishCatalogue.Access, WishCatalogue.StepFree), seeded);
        Assert.Contains(new Trait(WishCatalogue.Access, WishCatalogue.Stairs), seeded);
    }

    private sealed class Fixed(string reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = reply } } } }))
            });
    }
}
