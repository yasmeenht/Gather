using System.ComponentModel.DataAnnotations;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;

using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Problems found in the final QA round of 28 December 2026. Each test failed before its fix.</summary>
public class FinalQaTests
{
    [Fact]
    public async Task TheSameSessionCannotBeAddedTwice()
    {
        using var s = new PlanningScenario();
        var (partner, session, _) = await SessionTests.SessionsAsync(s);
        var service = new SessionService(s.Db);
        HubSessionInput At(TimeOnly time, int repeat = 1) => new(session.ActivityId, session.SessionDate, time, 8, repeat);

        Assert.Equal(RoomOutcome.Conflict, (await service.SaveAsync(partner, null, At(session.StartTime), default)).Outcome);
        Assert.Equal(RoomOutcome.Conflict, (await service.SaveAsync(partner, null, At(session.StartTime, 3), default)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.SaveAsync(partner, null, At(session.StartTime.AddHours(3)), default));
        session.Status = "cancelled";
        await s.Db.SaveChangesAsync();
        Assert.Equal(RoomResult.Ok, await service.SaveAsync(partner, null, At(session.StartTime), default));
    }

    [Fact]
    public async Task ASessionCannotStartInThePast()
    {
        using var s = new PlanningScenario();
        var (partner, session, _) = await SessionTests.SessionsAsync(s);
        var today = PartnerVisibility.AmmanToday();
        var service = new SessionService(s.Db);
        // Midnight of today has always passed.
        Assert.Contains("already passed", (await service.SaveAsync(partner, null, new(session.ActivityId, today, new(0, 0), 8), default)).Message);
        Assert.Contains("already passed", (await service.SaveAsync(partner, session.Id, new(session.ActivityId, today, new(0, 0), 8), default)).Message);
    }

    public sealed class Sample
    {
        [Required] public string? FirstName { get; set; }
        [Range(1, short.MaxValue)] public short Capacity { get; set; }
        [Range(1, 5)] public int Rating { get; set; }
        [RegularExpression("a|b")] public string? Kind { get; set; }
        [StringLength(3)] public string? Code { get; set; }
        [Required(ErrorMessage = "Own words.")] public string? Reason { get; set; }
        [MaxLength(2)] public string[]? Names { get; set; }
    }

    [Fact]
    public void ValidationSentencesSayWhatToDo()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddControllers(options => options.ModelMetadataDetailsProviders.Add(new FormMessages()));
        using var provider = services.BuildServiceProvider();
        var metadata = provider.GetRequiredService<IModelMetadataProvider>().GetMetadataForType(typeof(Sample));
        string Text(string name)
        {
            var rule = metadata.Properties[name]!.ValidatorMetadata.OfType<ValidationAttribute>().First();
            return rule.FormatErrorMessage(name);
        }

        Assert.Equal("First name is missing.", Text("FirstName"));
        Assert.Equal("Capacity must be 1 or more.", Text("Capacity"));
        Assert.Equal("Rating must be from 1 to 5.", Text("Rating"));
        Assert.Equal("Choose a valid kind.", Text("Kind"));
        Assert.Equal("Code can have at most 3 characters.", Text("Code"));
        Assert.Equal("Own words.", Text("Reason"));
        Assert.NotEmpty(Text("Names"));     // a rule without a sentence of ours keeps the standard one and does not crash
    }

    [Fact]
    public void ASessionThatHasBegunIsNoLongerUpcoming()
    {
        var now = PartnerVisibility.AmmanNow();
        Assert.True(At(now.AddMinutes(-5)).Started);
        Assert.False(At(now.AddMinutes(5)).Started);
        static WorkspaceSession At(DateTime time) => new(1, 1, DateOnly.FromDateTime(time), TimeOnly.FromDateTime(time), 8, 0, "open");
    }

    [Fact]
    public async Task AnInvitationComesBeforeOlderRooms()
    {
        using var s = new PlanningScenario();
        // Twenty rooms of the member's own already wait for them; then somebody invites them.
        for (var i = 0; i < 20; i++)
        {
            var own = new Room { Name = $"Own {i}", GatherType = "restaurant", JoinCode = $"OWNROOM{i:00}", CreatedBy = Member, StartDate = Day, EndDate = Day };
            own.RoomMembers.Add(new RoomMember { UserId = Member, Role = "manager", Status = "joined" });
            s.Db.Rooms.Add(own);
        }
        await s.Db.SaveChangesAsync();
        await s.Db.RoomMembers.Where(row => row.RoomId == s.Room.Id && row.UserId == Member).ExecuteUpdateAsync(set => set.SetProperty(row => row.Status, "invited"));
        s.Db.ChangeTracker.Clear();

        var page = new RoomsPageService(s.Rooms, null!, new DesignCatalog(new TestEnvironment()), null!);
        Assert.Equal(s.Room.Name, (await page.ListAsync(Member, "Member", null, default)).Rooms[0].Name);
    }
}
