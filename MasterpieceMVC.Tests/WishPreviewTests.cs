using System.ComponentModel.DataAnnotations;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Rooms;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Q1: "We understood your priority as…" stays empty when AI is off, the wish is too long, or the hourly limit is used up.</summary>
public class WishPreviewTests
{
    [Fact]
    public async Task NoLabelsWhenAiIsOffOrTextTooLong()
    {
        using var s = new PlanningScenario();
        var cache = new MemoryCache(new MemoryCacheOptions());
        var quota = new AiQuota(cache);
        var page = new PreferencesPageService(s.Preferences, null!, null!,
            new WishReader(new AiChatClient(new HttpClient()), Options.Create(new AiOptions())), quota, cache);
        Assert.Empty(await page.WishLabelsAsync(s.Room.Id, Member, default));   // no saved wish

        var draft = Answer(submit: false);
        draft.Wishes = "Only outdoors";
        Assert.Equal(RoomOutcome.Ok, (await s.Preferences.SaveAsync(s.Room.Id, Member, draft)).Outcome);
        s.Db.ChangeTracker.Clear();
        Assert.Empty(await page.WishLabelsAsync(s.Room.Id, Member, default));
        Assert.Empty(await page.WishLabelsAsync(s.Room.Id, Member, default));   // the same wish is not read twice
        for (var i = 1; i < AiQuota.WishPreviewPerHour; i++) Assert.True(quota.TryTake(Member, "wish-preview", AiQuota.WishPreviewPerHour));
        Assert.False(quota.TryTake(Member, "wish-preview", AiQuota.WishPreviewPerHour));   // the first call above counted

        // A wish over 300 characters is refused by the form, so it never reaches the AI.
        draft.Wishes = new string('a', 301);
        Assert.False(Validator.TryValidateObject(draft, new ValidationContext(draft), null, validateAllProperties: true));
    }
}
