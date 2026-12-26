using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Tests;

public class DashboardNextPlanTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);

    [Fact]
    public void AnOldPlanIsNotComingUp()
    {
        var rooms = new[] { Room("last year", "final", new(2025, 12, 31)), Room("yesterday", "final", Today.AddDays(-1)), Room("done", "done", Today), Room("later", "final", Today.AddDays(20)), Room("next", "final", Today.AddDays(3)) };
        Assert.Equal("next", DashboardService.NextPlan(rooms, Today)?.Name);
    }

    [Fact]
    public void APlanForTodayIsStillComingUp() =>
        Assert.Equal("today", DashboardService.NextPlan([Room("next", "final", Today.AddDays(1)), Room("today", "final", Today)], Today)?.Name);

    [Fact]
    public void WithoutAPlannedDayTheLastPossibleDayCounts()
    {
        Assert.Null(DashboardService.NextPlan([Room("old", "final", null, Today.AddDays(-2))], Today));
        Assert.Equal("open", DashboardService.NextPlan([Room("open", "final", null, Today.AddDays(2))], Today)?.Name);
    }

    private static RoomDto Room(string name, string stage, DateOnly? planned, DateOnly? end = null) =>
        new("1", name, "restaurant", "Amman", null, "", "", "", stage, end ?? planned ?? Today, end ?? planned ?? Today, "", "", "", "", [],
            new Dictionary<string, string>(), null, null!, null, null, "") { PlannedDate = planned };
}
