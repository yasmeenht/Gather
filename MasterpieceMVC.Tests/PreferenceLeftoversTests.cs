using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Q6: the page no longer sends details and limits; leaving them out keeps what was saved.</summary>
public class PreferenceLeftoversTests
{
    [Fact]
    public async Task LeftOutDetailsAndLimitsKeepTheSavedValues()
    {
        using var s = new PlanningScenario();
        var first = Answer(submit: false);
        first.Details = "Old note";
        first.Limits = ["No stairs"];
        Assert.Equal(RoomOutcome.Ok, (await s.Preferences.SaveAsync(s.Room.Id, Member, first)).Outcome);
        s.Db.ChangeTracker.Clear();

        var later = Answer(submit: false);
        later.Details = null;
        later.Limits = null;
        Assert.Equal(RoomOutcome.Ok, (await s.Preferences.SaveAsync(s.Room.Id, Member, later)).Outcome);
        var saved = await s.Db.Preferences.AsNoTracking().SingleAsync(p => p.Member.UserId == Member);
        Assert.Equal("Old note", saved.Details);
        Assert.Contains("No stairs", saved.Limits);
    }
}
