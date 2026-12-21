using MasterpieceMVC.Controllers.Api;
using MasterpieceMVC.Services.Ai;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Q1: no preview when AI is off, the text is too long, or the hourly limit is used up.</summary>
public class WishPreviewTests
{
    [Fact]
    public async Task NoLabelsWhenAiIsOffOrTextTooLong()
    {
        using var s = new PlanningScenario();
        var quota = new AiQuota(new MemoryCache(new MemoryCacheOptions()));
        var controller = new AiApiController(null!, null!, null!,
            new WishReader(new AiChatClient(new HttpClient()), Options.Create(new AiOptions())), quota)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = s.As(Member).User } }
        };
        Assert.Null((await controller.WishPreview(new PlanSentenceInput("Only outdoors"), default)).Value!.Labels);
        Assert.Null((await controller.WishPreview(new PlanSentenceInput(new string('a', 301)), default)).Value!.Labels);
        for (var i = 1; i < AiQuota.WishPreviewPerHour; i++) Assert.True(quota.TryTake(Member, "wish-preview", AiQuota.WishPreviewPerHour));
        Assert.False(quota.TryTake(Member, "wish-preview", AiQuota.WishPreviewPerHour));   // the first call above counted
    }
}
