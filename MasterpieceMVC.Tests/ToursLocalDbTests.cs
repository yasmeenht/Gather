using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Tours;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MasterpieceMVC.Tests;

/// <summary>Guided tours against real SQL Server: from the answers to a confirmed request, and two groups that want the same guide.</summary>
[Collection(VotingLocalDbCollection.Name)]
public class ToursLocalDbTests(VotingLocalDbFixture database)
{
    private static readonly DateOnly Day = PartnerVisibility.AmmanToday().AddDays(12);
    private static TimeOnly At(int hour) => new(hour, 0);

    [Fact]
    public async Task ATourGoesFromTheShortlistToAConfirmedRequestAtThePromisedPrice()
    {
        await using var db = database.CreateContext();
        var (guide, tour) = await GuideAsync(db);
        var room = await RoomAsync(db);
        Assert.Equal(RoomResult.Ok, await new PreferenceService(db).SaveAsync(room.Id, room.CreatedBy, new() { Budget = 60, Submit = true, Slots = [new() { Date = Day, FromHour = 9, ToHour = 18 }] }));
        db.ChangeTracker.Clear();
        await SecondPerson.JoinAsync(db, room.Id);
        var candidates = new CandidateService(db);
        var queries = new RoomQueryService(db, new PlanningScenario.TestEnvironment(), new VotingService(db));
        var items = (await new RecommendationService(db, candidates, queries).GenerateAsync(room.Id, room.CreatedBy, new(Generate: true))).Payload!.Items;
        var item = Assert.Single(items, row => row.Tour?.Id == tour);
        await db.Recommendations.Where(row => row.Id == item.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.IsFinal, true)
            .SetProperty(row => row.PlannedDate, Day).SetProperty(row => row.PlannedTime, At(10)).SetProperty(row => row.LockedAt, DateTime.UtcNow).SetProperty(row => row.LockedBy, room.CreatedBy));
        await db.Rooms.Where(row => row.Id == room.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.Stage, "final"));
        db.ChangeTracker.Clear();

        var requests = new RequestService(db);
        Assert.Equal(RoomResult.Ok, await requests.CreateAsync(room.Id, room.CreatedBy, new(guide.Id, Day, At(10), 2, null, null, null, null), default));
        var sent = await db.PartnerRequests.AsNoTracking().SingleAsync(row => row.RoomId == room.Id);
        Assert.Equal((tour, 27m, (short?)240), (sent.TourId!.Value, sent.UnitPrice!.Value, sent.VisitMinutes));   // half of the 40 for the guide, and 7 for the entry

        // A higher price later does not reach a group that already asked.
        await db.TourPackages.Where(row => row.ListingId == tour).ExecuteUpdateAsync(set => set.SetProperty(row => row.GroupPrice, 400m));
        db.ChangeTracker.Clear();
        Assert.Equal(RoomResult.Ok, await requests.MoveAsync(guide.Id, sent.Id, guide.OwnerId, ReservationAction.Confirm, default));
        Assert.Equal(27m, await db.PartnerRequests.Where(row => row.Id == sent.Id).Select(row => row.UnitPrice).SingleAsync());
    }

    [Fact]
    public async Task TwoGroupsCannotGetTheSameGuideAtOnce()
    {
        await using var db = database.CreateContext();
        var (guide, tour) = await GuideAsync(db);
        var first = await RequestAsync(db, guide, tour, null, At(9), 3);
        var second = await RequestAsync(db, guide, tour, null, At(11), 3);     // the first tour ends at 13:00
        var outcomes = await ConfirmBothAsync(guide, first, second);
        Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Ok);
        Assert.Contains("already leads a tour", Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Conflict).Message);
    }

    [Fact]
    public async Task TwoGroupsCannotShareTheLastSeatsOfADate()
    {
        await using var db = database.CreateContext();
        var (guide, tour) = await GuideAsync(db, fixedDates: true);
        var date = new TourDeparture { TourId = tour, StartsOn = Day, StartTime = At(9), Seats = 10, OtherSeats = 1 };
        db.TourDepartures.Add(date);
        await db.SaveChangesAsync();
        var first = await RequestAsync(db, guide, tour, date.Id, At(9), 5);
        var second = await RequestAsync(db, guide, tour, date.Id, At(9), 5);
        var outcomes = await ConfirmBothAsync(guide, first, second);
        Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Ok);
        Assert.Contains("Only 4 seats", Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Conflict).Message);

        // The date is cancelled: both requests end, and the seats are free again.
        db.ChangeTracker.Clear();
        var partner = await db.Partners.SingleAsync(row => row.Id == guide.Id);
        Assert.Equal(RoomResult.Ok, await new TourService(db).CancelAsync(partner, date.Id, "Storm.", default));
        await db.SaveChangesAsync();
        Assert.Equal([RequestStatus.Cancelled, RequestStatus.Declined], await db.PartnerRequests.Where(row => row.DepartureId == date.Id).Select(row => row.Status).Order().ToListAsync());
    }

    private async Task<RoomResult[]> ConfirmBothAsync(Partner guide, int first, int second)
    {
        // Saving is slow on purpose. Without the lock on the guide both would see a free day.
        await using var one = database.CreateContext(new SlowSave());
        await using var two = database.CreateContext(new SlowSave());
        return await Task.WhenAll(new RequestService(one).MoveAsync(guide.Id, first, guide.OwnerId, ReservationAction.Confirm, default),
            new RequestService(two).MoveAsync(guide.Id, second, guide.OwnerId, ReservationAction.Confirm, default));
    }

    private static async Task<(Partner Guide, int Tour)> GuideAsync(Data.GatherDbContext db, bool fixedDates = false)
    {
        var owner = Person();
        var now = DateTime.UtcNow;
        var guide = new Partner
        {
            Name = "Tour guide", PartnerType = "guide", Owner = owner, IsPublished = true, SetupDoneAt = now, CityId = 1, Email = owner.Email!, Phone = "0790000000", ToursPerDay = 3,
            Application = new PartnerApplication
            {
                User = owner, PartnerType = "guide", CityId = 1, Status = "approved", BusinessName = "Tour guide", OwnerName = "Owner", Area = "Test area", Whatsapp = "0790000000",
                Email = owner.Email!, Phone = "0790000000", MapUrl = "https://example.test/map", Answers = "{}", ConsentedAt = now, ReviewedAt = now, ReviewedByUser = owner
            }
        };
        db.PartnerSubscriptions.Add(new PartnerSubscription { Partner = guide, PlanCode = "trial", Status = "active",
            StartsOn = PartnerVisibility.AmmanToday().AddDays(-1), EndsOn = PartnerVisibility.AmmanToday().AddDays(3), ReviewedAt = now, ReviewedByUser = owner });
        var place = new Place { Name = "Tour place " + Guid.NewGuid().ToString("N")[..6], Kind = "destination", Category = "Park", Status = "live", PriceFrom = 7 };
        db.Places.Add(place);
        await db.SaveChangesAsync();
        var name = "Tour " + Guid.NewGuid().ToString("N")[..8];
        Assert.Equal(RoomResult.Ok, await new TourService(db).SaveAsync(guide, null,
            new() { Name = name, Summary = "A good day.", Stops = [place.Id], Hours = 4, GroupPrice = 40, MaxGroup = 10, FixedDates = fixedDates }, null, _ => { }, default));
        await db.SaveChangesAsync();
        return (guide, await db.TourPackages.Where(row => row.Name == name).Select(row => row.ListingId).SingleAsync());
    }

    private static async Task<Room> RoomAsync(Data.GatherDbContext db, string stage = "prefs")
    {
        var manager = Person();
        var room = new Room { CreatedByUser = manager, Name = "Trip", GatherType = "tourism", WantsGuide = true, CityId = 1, Stage = stage,
            JoinCode = Guid.NewGuid().ToString("N")[..16], StartDate = Day, EndDate = Day };
        room.RoomMembers.Add(new RoomMember { User = manager, Role = "manager", Status = "joined", JoinedAt = DateTime.UtcNow });
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return room;
    }

    private static async Task<int> RequestAsync(Data.GatherDbContext db, Partner guide, int tour, int? departure, TimeOnly time, short people)
    {
        var room = await RoomAsync(db, "final");
        db.Recommendations.Add(new Recommendation { RoomId = room.Id, Rank = 1, PartnerId = guide.Id, TourId = tour, DepartureId = departure, Title = "Trip", Reasons = "[]", IsFinal = true,
            PlannedDate = Day, PlannedTime = time, LockedAt = DateTime.UtcNow, LockedBy = room.CreatedBy });
        var row = new PartnerRequest { PartnerId = guide.Id, RoomId = room.Id, TourId = tour, DepartureId = departure, RequestedBy = room.CreatedBy, RequestedDate = Day, RequestedTime = time,
            GroupSize = people, TotalBudget = 500, VisitMinutes = 240, UnitPrice = 15 };
        db.PartnerRequests.Add(row);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return row.Id;
    }

    private static ApplicationUser Person()
    {
        var email = $"tour-{Guid.NewGuid():N}@example.test";
        return new ApplicationUser { FullName = "Tour test", UserName = email, Email = email };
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
