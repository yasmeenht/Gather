using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class NotificationAccessTests
{
    [Fact]
    public async Task PendingMemberCannotReadSendOrClearOtherPeoplesNotifications()
    {
        using var s = new PlanningScenario(pending: true);
        var request = new PartnerRequest
        {
            RoomId = s.Room.Id, RequestedBy = Manager, RequestedDate = Day, GroupSize = 2,
            Partner = new Partner
            {
                OwnerId = Member, PartnerType = "restaurant", Name = "Test",
                Application = new PartnerApplication { UserId = Member, PartnerType = "restaurant", Status = "approved" }
            }
        };
        s.Db.Add(request);
        await s.Db.SaveChangesAsync();
        var chat = new ConversationService(s.Db);
        var bell = new NotificationService(s.Db);
        Assert.Equal(RoomResult.Ok, await chat.SendAsync(request.Id, Manager, "Reservation question", default));
        var notice = Assert.Single(await bell.ListAsync(Member, default));
        Assert.Empty(await bell.ListAsync(Third, default));
        Assert.False(await bell.ReadAsync(Third, notice.Id, default));
        Assert.Null(await chat.ThreadsAsync(s.Room.Id, Third, default));
        Assert.Null(await chat.OpenAsync(request.Id, Third, default));
        Assert.Equal(RoomResult.NotFound, await chat.SendAsync(request.Id, Third, "Reply", default));
        Assert.Equal(1, await bell.CountAsync(Member, default));
        Assert.NotNull(await chat.OpenAsync(request.Id, Member, default));
        Assert.Equal(0, await bell.CountAsync(Member, default));
        Assert.Equal(RoomResult.Ok, await chat.SendAsync(request.Id, Member, "Confirmed", default));
        Assert.Equal(1, await bell.CountAsync(Manager, default));
        Assert.Equal(0, await bell.CountAsync(Third, default));
        Assert.Equal(2, s.Db.RequestMessages.Count());
    }
}

[Collection(VotingLocalDbCollection.Name)]
public class PhotoModerationLocalDbTests(VotingLocalDbFixture database)
{
    [Fact]
    public async Task SqlSavedMatchKeepsSuggestionSeparateFromLockedColumns()
    {
        await using var db = database.CreateContext();
        string key = Guid.NewGuid().ToString("N");
        var manager = new ApplicationUser { UserName = key, FullName = "Test", Email = key + "@example.test", EmailConfirmed = true };
        var room = new Room { CreatedByUser = manager, Name = "SQL matching", JoinCode = key[..12],
            GatherType = "tourism", Stage = "prefs", StartDate = Day, EndDate = Day };
        db.RoomMembers.Add(new RoomMember { Room = room, User = manager, Role = "manager", Status = "joined", JoinedAt = DateTime.UtcNow });
        db.Places.Add(new Place { Name = "Test destination", Category = "Park", Kind = "destination", Status = "live", PriceFrom = 5 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(RoomResult.Ok, await new PreferenceService(db).SaveAsync(room.Id, manager.Id, Answer()));
        db.ChangeTracker.Clear();
        var alone = await new RecommendationService(db, new CandidateService(db), new RoomQueryService(db, new MailEnvironment("Testing"), new VotingService(db))).GenerateAsync(room.Id, manager.Id, new(Generate: true));
        Assert.Equal(RecommendationService.TooFewPeople, alone.Fail!.Message);
        await SecondPerson.JoinAsync(db, room.Id);
        var queries = new RoomQueryService(db, new MailEnvironment("Testing"), new VotingService(db));
        var matches = new RecommendationService(db, new CandidateService(db), queries);
        var result = await matches.GenerateAsync(room.Id, manager.Id, new(Generate: true));
        Assert.Null(result.Fail);
        Assert.NotEmpty(result.Payload!.Items);
        var rows = await db.Recommendations.AsNoTracking().Where(r => r.RoomId == room.Id).ToListAsync();
        Assert.NotEmpty(rows);
        Assert.All(rows, row =>
        {
            Assert.Null(row.PlannedDate);
            Assert.Null(row.PlannedTime);
            Assert.NotNull(RecommendationService.SavedFairness(row.RuleScores));
            Assert.Equal(240, RecommendationService.SavedDuration(row.RuleScores));
        });
    }

    [Fact]
    public async Task PhotoModerationRequiresAdminAndKeepsAuditHistory()
    {
        await using var db = database.CreateContext();
        var seed = await VotingLocalDbFixture.SeedRoomAsync(db);
        var admin = seed.Users[2];
        admin.EmailConfirmed = true;
        var role = await db.Roles.SingleAsync(r => r.Name == MasterpieceMVC.Models.AppRoles.Admin);
        db.UserRoles.Add(new IdentityUserRole<int> { RoleId = role.Id, UserId = admin.Id });
        var photo = new Photo { UserId = seed.Users[0].Id, Url = "/test-only.jpg" };
        var report = new Report { ReporterId = seed.Users[1].Id, Photo = photo, Reason = "spam" };
        db.Reports.Add(report);
        await db.SaveChangesAsync();
        var service = new ReportService(db);
        Assert.Equal(403, (await service.ResolveAsync(report.Id, "remove", report.ReporterId, default)).StatusCode);
        Assert.Equal(204, (await service.ResolveAsync(report.Id, "remove", admin.Id, default)).StatusCode);
        Assert.Equal(409, (await service.ResolveAsync(report.Id, "dismiss", admin.Id, default)).StatusCode);
        await db.Entry(photo).ReloadAsync();
        await db.Entry(report).ReloadAsync();
        Assert.NotNull(photo.RemovedAt);
        Assert.Equal("removed", report.Status);
        Assert.Equal(admin.Id, report.ReviewedBy);
    }
}
