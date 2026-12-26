using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Events;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MasterpieceMVC.Tests;

/// <summary>Real SQL Server locks: one event never gets two organisers, the last chairs go to one event, and two clicks make one version.</summary>
[Collection(VotingLocalDbCollection.Name)]
public class EventStudioLocalDbTests(VotingLocalDbFixture database)
{
    private static readonly DateOnly Day = PartnerVisibility.AmmanToday().AddDays(20);

    [Fact]
    public async Task OneEventCannotBeConfirmedWithTwoOrganisersAtOnce()
    {
        await using var db = database.CreateContext();
        var event1 = await EventAsync(db);
        var a = await StudioAsync(db, event1, await OrganiserAsync(db), chairs: 5);
        var b = await StudioAsync(db, event1, await OrganiserAsync(db), chairs: 5);
        var outcomes = await BothAsync(one => one.ConfirmAsync(a.Id, event1.CreatedBy, 1, null, default), two => two.ConfirmAsync(b.Id, event1.CreatedBy, 1, null, default));
        Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Ok);
        var statuses = await db.PartnerRequests.Where(row => row.RoomId == event1.Id).Select(row => row.Status).Order().ToListAsync();
        Assert.Equal([RequestStatus.Closed, RequestStatus.Confirmed], statuses);
    }

    [Theory]
    [InlineData(1, "fully booked")]
    [InlineData(5, "Only 4 of Chair")]
    public async Task TwoEventsCannotTakeTheSameDayOrTheLastChairs(byte perDay, string reason)
    {
        await using var db = database.CreateContext();
        var organiser = await OrganiserAsync(db, perDay);
        var (event1, event2) = (await EventAsync(db), await EventAsync(db));
        var a = await StudioAsync(db, event1, organiser, chairs: 6);
        var b = await StudioAsync(db, event2, organiser, chairs: 6);
        var outcomes = await BothAsync(one => one.ConfirmAsync(a.Id, event1.CreatedBy, 1, null, default), two => two.ConfirmAsync(b.Id, event2.CreatedBy, 1, null, default));
        Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Ok);
        Assert.Contains(reason, Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Conflict).Message);
    }

    [Fact]
    public async Task DifferentEventsWithDifferentOrganisersDoNotWaitForEachOtherForever()
    {
        await using var db = database.CreateContext();
        var (event1, event2) = (await EventAsync(db), await EventAsync(db));
        var a = await StudioAsync(db, event1, await OrganiserAsync(db), chairs: 5);
        var b = await StudioAsync(db, event2, await OrganiserAsync(db), chairs: 5);
        var outcomes = await BothAsync(one => one.ConfirmAsync(a.Id, event1.CreatedBy, 1, null, default), two => two.ConfirmAsync(b.Id, event2.CreatedBy, 1, null, default));
        Assert.All(outcomes, row => Assert.Equal(RoomOutcome.Ok, row.Outcome));
    }

    [Fact]
    public async Task AnUnsentBasketIsSeenOnlyByItsOwner()
    {
        await using var db = database.CreateContext();
        var (room, organiser) = (await EventAsync(db), await OrganiserAsync(db));
        var request = await StudioAsync(db, room, organiser, chairs: 5);
        Assert.Equal(RoomResult.Ok, (await new StudioService(db, new(db), new()).KeepAsync(request.Id, room.CreatedBy, 1, [new("feature", organiser.Chair, 9, null)], default)).Result);
        db.ChangeTracker.Clear();
        var view = new StudioViewService(db, new(db));
        var (mine, theirs) = (await view.GetAsync(request.Id, room.CreatedBy, default), await view.GetAsync(request.Id, organiser.Owner, default));
        Assert.Equal((9, 18m), (Assert.Single(mine!.Lines).Quantity, mine.Total));
        Assert.Equal((5, 10m, true), (Assert.Single(theirs!.Lines).Quantity, theirs.Total, theirs.OtherStarted));
        Assert.Null(await view.GetAsync(request.Id, (await OrganiserAsync(db)).Owner, default));
    }

    [Fact]
    public async Task TwoClicksOnSendMakeOneVersion()
    {
        await using var db = database.CreateContext();
        var room = await EventAsync(db);
        var request = await StudioAsync(db, room, await OrganiserAsync(db), chairs: 5);
        var chair = await db.OfferItems.Where(row => row.RequestId == request.Id).Select(row => row.SourceId).SingleAsync();
        Func<StudioService, Task<RoomResult>> send = studio => studio.SendAsync(request.Id, room.CreatedBy, 1, [new("feature", chair, 7, null)], null, default);
        var outcomes = await BothAsync(send, send);
        Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Ok);
        Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Conflict);
        Assert.Equal(2, await db.EventProposals.CountAsync(row => row.RequestId == request.Id));
    }

    private async Task<RoomResult[]> BothAsync(Func<StudioService, Task<RoomResult>> first, Func<StudioService, Task<RoomResult>> second)
    {
        // Saving is slow on purpose, so both are inside at the same time when the locks are missing.
        await using var one = database.CreateContext(new SlowSave());
        await using var two = database.CreateContext(new SlowSave());
        return await Task.WhenAll(first(new(one, new(one), new())), second(new(two, new(two), new())));
    }

    private static async Task<(int Partner, int Owner, int Chair)> OrganiserAsync(Data.GatherDbContext db, byte perDay = 1)
    {
        var owner = Person();
        var now = DateTime.UtcNow;
        var partner = new Partner
        {
            Name = "Organiser", PartnerType = "events", Owner = owner, IsPublished = true, SetupDoneAt = now, CityId = 1, Email = owner.Email!, Phone = "0790000000",
            Application = new PartnerApplication
            {
                User = owner, PartnerType = "events", CityId = 1, Status = "approved", BusinessName = "Organiser", OwnerName = "Owner", Area = "Test area", Whatsapp = "0790000000",
                Email = owner.Email!, Phone = "0790000000", MapUrl = "https://example.test/map", Answers = "{}", ConsentedAt = now, ReviewedAt = now, ReviewedByUser = owner
            }
        };
        db.PartnerSubscriptions.Add(new PartnerSubscription { Partner = partner, PlanCode = "trial", Status = "active",
            StartsOn = PartnerVisibility.AmmanToday().AddDays(-1), EndsOn = PartnerVisibility.AmmanToday().AddDays(3), ReviewedAt = now, ReviewedByUser = owner });
        await db.SaveChangesAsync();
        var chair = new EventFeature { PartnerId = partner.Id, Name = "Chair", Category = "furniture", Price = 2, Unit = "per_item", Available = 10 };
        db.EventFeatures.Add(chair);
        db.EventSettings.Add(new EventSettings { PartnerId = partner.Id, EventsPerDay = perDay });
        await db.SaveChangesAsync();
        return (partner.Id, partner.OwnerId, chair.Id);
    }

    private static async Task<Room> EventAsync(Data.GatherDbContext db)
    {
        var customer = Person();
        var room = new Room { CreatedByUser = customer, Name = "Event", GatherType = "other", CityId = 1, Stage = "setup", JoinCode = Guid.NewGuid().ToString("N")[..16],
            StartDate = Day, EndDate = Day, EventTime = new(18, 0), EventBudget = 500, GuestCount = 10, OccasionId = 1 };
        room.RoomMembers.Add(new RoomMember { User = customer, Role = "manager", Status = "joined", JoinedAt = DateTime.UtcNow });
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return room;
    }

    /// <summary>A studio in which the organiser has just sent version 1.</summary>
    private static async Task<PartnerRequest> StudioAsync(Data.GatherDbContext db, Room room, (int Partner, int Owner, int Chair) organiser, int chairs)
    {
        var now = DateTime.UtcNow;
        var request = new PartnerRequest { PartnerId = organiser.Partner, RoomId = room.Id, RequestedBy = room.CreatedBy, Intent = "brief", RequestedDate = Day, RequestedTime = new(18, 0),
            GroupSize = 10, TotalBudget = 500, Status = RequestStatus.InProgress, Studio = new EventStudio { OpenedAt = now, TurnSince = now } };
        db.PartnerRequests.Add(request);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(RoomResult.Ok, await new StudioService(db, new(db), new()).SendAsync(request.Id, organiser.Owner, 0, [new("feature", organiser.Chair, chairs, null)], null, default));
        db.ChangeTracker.Clear();
        return request;
    }

    private static ApplicationUser Person()
    {
        var email = $"event-{Guid.NewGuid():N}@example.test";
        return new ApplicationUser { FullName = "Event test", UserName = email, Email = email };
    }

    private sealed class SlowSave : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken token = default)
        {
            await Task.Delay(400, token);
            return result;
        }
    }
}
