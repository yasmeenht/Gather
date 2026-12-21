using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Tests;

// Uses the existing disposable Gather_Tests collection, never the application connection.
[Collection(VotingLocalDbCollection.Name)]
public class RoomInvitationRulesLocalDbTests(VotingLocalDbFixture database)
{
    private static RoomQueryService Queries(GatherDbContext db) => new(db, new MailEnvironment("Testing"), new VotingService(db));
    private static RoomService Membership(GatherDbContext db) => new(db, Queries(db), null!, null!);

    private static async Task<(int Room, int Manager, int Friend, int Member)> SetupAsync(GatherDbContext db)
    {
        var key = Guid.NewGuid().ToString("N");
        ApplicationUser User(string name)
        {
            var email = $"{name}-{key}@example.test";
            return new ApplicationUser
            {
                FullName = name, Email = email, UserName = email, EmailConfirmed = true,
                NormalizedUserName = email.ToUpperInvariant(), NormalizedEmail = email.ToUpperInvariant()
            };
        }
        var manager = User("Manager");
        var friend = User("Invitee");
        var room = new Room
        {
            CreatedByUser = manager, Name = "Invitation rules", JoinCode = key[..12], GatherType = "tourism",
            Stage = "prefs", StartDate = PlanningScenario.Day, EndDate = PlanningScenario.Day
        };
        var invited = new RoomMember { Room = room, User = friend, Status = "invited" };
        db.RoomMembers.AddRange(invited, new RoomMember
        {
            Room = room, User = manager, Role = "manager", Status = "joined", JoinedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var submitted = await new PreferenceService(db, null!).SaveAsync(room.Id, manager.Id, PlanningScenario.Answer());
        Assert.Equal(RoomResult.Ok, submitted);
        db.ChangeTracker.Clear();
        return (room.Id, manager.Id, friend.Id, invited.Id);
    }

    [Fact]
    public async Task PendingInvitationStopsGenerationAndVotingOnLegacyResults()
    {
        await using var db = database.CreateContext();
        var seed = await SetupAsync(db);
        var matches = new RecommendationService(db, new CandidateService(db), Queries(db), new RuleRanker());
        var result = await matches.GenerateAsync(seed.Room, seed.Manager, new(Generate: true));
        Assert.Equal(RecommendationService.InvitationWaitingMessage, result.Fail?.Message);
        await db.Rooms.Where(r => r.Id == seed.Room).ExecuteUpdateAsync(u => u.SetProperty(r => r.Stage, "recs"));
        db.Recommendations.Add(new Recommendation
        {
            RoomId = seed.Room, Title = "Garden", Rank = 1, Place = new Place { Name = "Garden", Category = "Park" }
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Invalid, (await new VotingService(db).OpenAsync(seed.Room, seed.Manager, "Manager")).Outcome);
        Assert.False(await db.VoteRounds.AnyAsync(v => v.RoomId == seed.Room));
    }

    [Fact]
    public async Task TwoRemindersCreateOnlyOneUnreadNudge()
    {
        await using var db = database.CreateContext();
        var seed = await SetupAsync(db);
        await using var other = database.CreateContext();
        Task<RoomResult> Remind(GatherDbContext context) =>
            Membership(context).RemindAsync(seed.Room, seed.Member, seed.Manager, default);
        var results = await Task.WhenAll(Remind(db), Remind(other));
        Assert.Single(results, r => r.Outcome == RoomOutcome.Ok);
        Assert.Single(results, r => r.Outcome == RoomOutcome.Conflict);
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.RoomId == seed.Room && n.Kind == "nudge"));
    }

    [Fact]
    public async Task LateMemberSubmitsOnceAndStaleResultsCannotOpenVoting()
    {
        await using var db = database.CreateContext();
        var seed = await SetupAsync(db);
        await db.Rooms.Where(r => r.Id == seed.Room).ExecuteUpdateAsync(u => u.SetProperty(r => r.Stage, "recs"));
        Assert.Equal(RoomResult.Ok, await Membership(db).AcceptAsync(seed.Room, seed.Friend));
        db.ChangeTracker.Clear();
        await using var other = database.CreateContext();
        Task<RoomResult> Submit(GatherDbContext context) =>
            new PreferenceService(context, null!).SaveAsync(seed.Room, seed.Friend, PlanningScenario.Answer());
        var outcomes = await Task.WhenAll(Submit(db), Submit(other));
        Assert.Single(outcomes, r => r.Outcome == RoomOutcome.Ok);
        Assert.Single(outcomes, r => r.Outcome == RoomOutcome.Conflict);
        db.ChangeTracker.Clear();
        db.Recommendations.Add(new Recommendation
        {
            RoomId = seed.Room, Title = "Old option", Rank = 1, CreatedAt = DateTime.UtcNow.AddDays(-1),
            Place = new Place { Name = "Old option", Category = "Park" }
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Conflict, (await new VotingService(db).OpenAsync(seed.Room, seed.Manager, "Manager")).Outcome);
        Assert.False(await db.VoteRounds.AnyAsync(v => v.RoomId == seed.Room));
    }
}
