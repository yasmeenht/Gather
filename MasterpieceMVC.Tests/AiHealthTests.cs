using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Admin;

namespace MasterpieceMVC.Tests;

/// <summary>X15: one ranking per room (rank 1), last 7 days, fallback reasons from the note.</summary>
public class AiHealthTests
{
    [Fact]
    public async Task CountsSourcesAndFallbackReasons()
    {
        using var s = new PlanningScenario();
        var now = new DateTime(2030, 5, 10, 12, 0, 0, DateTimeKind.Utc);
        void Add(int rank, string by, string? note, int daysAgo) => s.Db.Recommendations.Add(new Recommendation
        {
            RoomId = s.Room.Id, Rank = (byte)rank, Title = "x", RankedBy = by, RankNote = note, CreatedAt = now.AddDays(-daysAgo)
        });
        Add(1, "groq", null, 1);
        Add(2, "groq", null, 1);                                       // same ranking, not counted twice
        Add(1, "rules", "main: timeout · backup: validation failed", 2);
        Add(1, "rules", "main: timeout", 3);
        Add(1, "fake", "Offline demo: no AI was called.", 4);
        Add(1, "groq", null, 9);                                       // older than 7 days
        await s.Db.SaveChangesAsync();

        var health = await new AiHealthService(s.Db).SummaryAsync(now);
        Assert.Equal(4, health.Rankings);
        Assert.Equal((25, 50, 25), (health.AiPercent, health.RulePercent, health.DemoPercent));
        Assert.Equal(new AiHealthReasonDto("timeout", 2), health.TopFallbackReasons[0]);
        Assert.Equal(new AiHealthReasonDto("validation failed", 1), health.TopFallbackReasons[1]);
        Assert.Equal("groq", health.Latest[0].Source);
    }
}
