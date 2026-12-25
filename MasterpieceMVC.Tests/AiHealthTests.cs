using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Admin;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>X15: totals about submitted wishes and the AI setup, without any text, member, room or key.</summary>
public class AiHealthTests
{
    [Fact]
    public async Task CountsConfirmedWishesOfTheLastSevenDays()
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member);
        var rows = s.Db.Preferences.OrderBy(p => p.Id).ToList();
        rows[0].Wishes = "private words";
        rows[0].PreferenceWishes.Add(new PreferenceWish { TagId = 17, Wanted = true, FromText = true });
        rows[0].PreferenceWishes.Add(new PreferenceWish { TagId = 34, Wanted = false });
        await s.Db.SaveChangesAsync();
        Assert.Equal(RoomOutcomeOk, (await s.Preferences.SaveAsync(s.Room.Id, Third, Answer(submit: false))).Outcome);   // a draft does not count

        var options = Microsoft.Extensions.Options.Options.Create(new MasterpieceMVC.Services.Ai.AiOptions
        {
            Enabled = true, Groq = { ApiKey = "secret", Models = ["main-model", "backup-model", "main-model"] }
        });
        var service = new AiHealthService(s.Db, options);
        var health = await service.SummaryAsync(DateTime.UtcNow.AddMinutes(1));
        Assert.Equal(new WishUseDto(2, 1, 1, 1), health.Wishes);
        Assert.Equal(new AiSetupDto(true, false, true, 2, 8, 15), health.Setup);
        var json = System.Text.Json.JsonSerializer.Serialize(health);
        Assert.DoesNotContain("secret", json);
        Assert.DoesNotContain("private", json);
        Assert.Equal(new WishUseDto(0, 0, 0, 0), (await service.SummaryAsync(DateTime.UtcNow.AddDays(9))).Wishes);
    }

    private const MasterpieceMVC.Services.Rooms.RoomOutcome RoomOutcomeOk = MasterpieceMVC.Services.Rooms.RoomOutcome.Ok;
}
