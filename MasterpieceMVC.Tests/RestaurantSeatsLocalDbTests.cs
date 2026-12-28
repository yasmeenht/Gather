using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MasterpieceMVC.Tests;

/// <summary>A restaurant against real SQL Server: offers in the price, full hours, and two confirmations at the same moment.</summary>
[Collection(VotingLocalDbCollection.Name)]
public class RestaurantSeatsLocalDbTests(VotingLocalDbFixture database)
{
    private static readonly DateOnly Day = PartnerVisibility.AmmanToday().AddDays(9);
    private static TimeOnly At(int hour, int minute = 0) => new(hour, minute);

    [Fact]
    public async Task AnOfferMakesAPlaceAffordableAndIsKeptAfterSending()
    {
        await using var db = database.CreateContext();
        var partner = await RestaurantAsync(db, price: 20, seats: 10);
        var offer = new Listing { Partner = partner, Kind = "offer", GroupOffer = new GroupOffer { Partner = partner, Title = "Lunch for all", PercentOff = 50,
            StartsOn = Day, EndsOn = Day, Days = (byte)(1 << (int)Day.DayOfWeek), FromTime = At(12), ToTime = At(15) } };
        db.Listings.Add(offer);
        var room = await RoomAsync(db, stage: "prefs");
        var answer = new PreferenceService(db);
        Assert.Equal(RoomResult.Ok, await answer.SaveAsync(room.Id, room.CreatedBy, new() { Budget = 12, Submit = true, Slots = [new() { Date = Day, FromHour = 10, ToHour = 20 }] }));
        db.ChangeTracker.Clear();
        var candidates = new CandidateService(db);

        // Its conditions were never checked, so 20 JD stays 20 JD.
        Assert.DoesNotContain((await candidates.FindAsync(room.Id))!.Candidates, row => row.PartnerId == partner.Id);
        await db.GroupOffers.Where(row => row.ListingId == offer.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.TermsChecked, true));
        var found = Assert.Single((await candidates.FindAsync(room.Id))!.Candidates, row => row.PartnerId == partner.Id).Facts;
        Assert.Equal((10m, At(12), "Lunch for all"), (found.PricePerPerson, found.Start!.Value, found.Offer!.Title));

        // Someone else sits there at noon: the next free time inside the offer wins.
        var other = await RoomAsync(db, "final", (Day, At(11), partner.Id));
        var sitting = await RequestAsync(db, partner, other, At(11), 10, RequestStatus.Confirmed);
        Assert.Equal(At(13), (await candidates.FindAsync(room.Id))!.Candidates.Single(row => row.PartnerId == partner.Id).Facts.Start);
        await db.PartnerRequests.Where(row => row.Id == sitting).ExecuteUpdateAsync(set => set.SetProperty(row => row.Status, RequestStatus.Cancelled));

        var queries = new RoomQueryService(db, new PlanningScenario.TestEnvironment(), new VotingService(db));
        await SecondPerson.JoinAsync(db, room.Id);
        var results = await new RecommendationService(db, candidates, queries).GenerateAsync(room.Id, room.CreatedBy, new(Generate: true));
        var item = Assert.Single(results.Payload!.Items, row => row.ProviderId == "partner-" + partner.Id);
        Assert.Equal(("Lunch for all", 50, false), (item.Offer!.Title, item.Offer.Percent, item.PriceChanged));
        var scores = await db.Recommendations.Where(row => row.Id == item.Id).Select(row => row.RuleScores).SingleAsync();
        Assert.Contains("does not apply", await candidates.LockProblemAsync(room.Id, partner.Id, null, null, Day, At(17), scores, default));
        Assert.Null(await candidates.LockProblemAsync(room.Id, partner.Id, null, null, Day, At(12, 30), scores, default));

        await db.Recommendations.Where(row => row.Id == item.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.IsFinal, true)
            .SetProperty(row => row.PlannedDate, Day).SetProperty(row => row.PlannedTime, At(12, 30)).SetProperty(row => row.LockedAt, DateTime.UtcNow).SetProperty(row => row.LockedBy, room.CreatedBy));
        await db.Rooms.Where(row => row.Id == room.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.Stage, "final"));
        db.ChangeTracker.Clear();
        var requests = new RequestService(db);
        ReservationInput Form() => new(partner.Id, Day, At(12, 30), 1, null, null, null, null);
        Assert.Equal(RoomResult.Ok, await requests.CreateAsync(room.Id, room.CreatedBy, Form(), default));
        var sent = await db.PartnerRequests.AsNoTracking().SingleAsync(row => row.RoomId == room.Id);
        Assert.Equal((10m, (byte?)50, "Lunch for all", (short?)120), (sent.UnitPrice, sent.DiscountPercent, sent.DiscountTitle, sent.VisitMinutes));

        // The restaurant ends the offer. This group keeps it, the next one does not get it.
        await db.GroupOffers.Where(row => row.ListingId == offer.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.EndedAt, DateTime.UtcNow));
        db.ChangeTracker.Clear();
        Assert.Equal(RoomResult.Ok, await requests.MoveAsync(partner.Id, sent.Id, partner.OwnerId, ReservationAction.Confirm, default));
        Assert.Equal(RoomResult.Ok, await requests.MoveAsync(partner.Id, sent.Id, partner.OwnerId, ReservationAction.Cancel, default, "Kitchen closed."));
        db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Conflict, (await requests.CreateAsync(room.Id, room.CreatedBy, Form(), default)).Outcome);
    }

    [Fact]
    public async Task TwoConfirmationsAtOnceCannotShareTheLastSeats()
    {
        await using var db = database.CreateContext();
        var partner = await RestaurantAsync(db, price: 5, seats: 10);
        var early = await RequestAsync(db, partner, await RoomAsync(db, "final", (Day, At(18), partner.Id)), At(18), 6);
        var late = await RequestAsync(db, partner, await RoomAsync(db, "final", (Day, At(19), partner.Id)), At(19), 6);
        db.ChangeTracker.Clear();

        // Saving is slow on purpose. Without the lock both would count ten free seats before either is saved.
        await using var first = database.CreateContext(new SlowSave());
        await using var second = database.CreateContext(new SlowSave());
        var outcomes = await Task.WhenAll(
            new RequestService(first).MoveAsync(partner.Id, early, partner.OwnerId, ReservationAction.Confirm, default),
            new RequestService(second).MoveAsync(partner.Id, late, partner.OwnerId, ReservationAction.Confirm, default));
        Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Ok);
        Assert.Contains("Only 4 of your Gather seats", Assert.Single(outcomes, row => row.Outcome == RoomOutcome.Conflict).Message);
        Assert.Equal(1, await db.PartnerRequests.CountAsync(row => row.PartnerId == partner.Id && row.Status == RequestStatus.Confirmed));

        // A cancellation gives the seats back, and fewer seats never remove a confirmed group.
        var (winner, loser) = outcomes[0].Outcome == RoomOutcome.Ok ? (early, late) : (late, early);
        var service = new RequestService(db);
        Assert.Equal(RoomResult.Ok, await service.MoveAsync(partner.Id, winner, partner.OwnerId, ReservationAction.Cancel, default, "Water damage."));
        Assert.Equal(RoomResult.Ok, await service.MoveAsync(partner.Id, loser, partner.OwnerId, ReservationAction.Confirm, default));
        await db.Partners.Where(row => row.Id == partner.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.GatherSeats, (short)2));
        Assert.Equal(-4, (await SeatPlan.LoadAsync(db, partner.Id, Day, default)).FreeDuring(Day, At(18, 30)));
        Assert.Equal(1, await db.PartnerRequests.CountAsync(row => row.PartnerId == partner.Id && row.Status == RequestStatus.Confirmed));
    }

    private static async Task<Partner> RestaurantAsync(Data.GatherDbContext db, decimal price, short seats)
    {
        var owner = Person();
        var now = DateTime.UtcNow;
        var partner = new Partner
        {
            Name = "Seat house", PartnerType = "restaurant", Owner = owner, IsPublished = true, SetupDoneAt = now, CityId = 1, Email = owner.Email!, Phone = "0790000000",
            MinGroup = 1, MaxGroup = 30, TotalSeats = 40, GatherSeats = seats,
            Application = new PartnerApplication
            {
                User = owner, PartnerType = "restaurant", CityId = 1, Status = "approved", BusinessName = "Seat house", OwnerName = "Owner", Area = "Test area",
                Email = owner.Email!, Phone = "0790000000", MapUrl = "https://example.test/map", Answers = "{}", ConsentedAt = now, ReviewedAt = now, ReviewedByUser = owner
            }
        };
        db.PartnerSubscriptions.Add(new PartnerSubscription { Partner = partner, PlanCode = "trial", Status = "active",
            StartsOn = PartnerVisibility.AmmanToday().AddDays(-1), EndsOn = PartnerVisibility.AmmanToday().AddDays(3), ReviewedAt = now, ReviewedByUser = owner });
        db.MenuItems.Add(new MenuItem { Name = "Dish", Price = price, Partner = partner, Category = new MenuCategory { Partner = partner, Name = "Main" },
            Listing = new Listing { Partner = partner, Kind = "menu_item" } });
        await db.SaveChangesAsync();
        return partner;
    }

    private static async Task<Room> RoomAsync(Data.GatherDbContext db, string stage, (DateOnly Date, TimeOnly Time, int PartnerId)? plan = null)
    {
        var manager = Person();
        var room = new Room { CreatedByUser = manager, Name = "Dinner", GatherType = "restaurant", CityId = 1, Stage = stage,
            JoinCode = Guid.NewGuid().ToString("N")[..16], StartDate = Day, EndDate = Day };
        room.RoomMembers.Add(new RoomMember { User = manager, Role = "manager", Status = "joined", JoinedAt = DateTime.UtcNow });
        db.Rooms.Add(room);
        if (plan is { } locked)
            db.Recommendations.Add(new Recommendation { Room = room, Rank = 1, PartnerId = locked.PartnerId, Title = "Seat house", Reasons = "[]", IsFinal = true,
                PlannedDate = locked.Date, PlannedTime = locked.Time, LockedAt = DateTime.UtcNow, LockedByUser = manager });
        await db.SaveChangesAsync();
        return room;
    }

    private static async Task<int> RequestAsync(Data.GatherDbContext db, Partner partner, Room room, TimeOnly time, short people, string status = RequestStatus.New)
    {
        var row = new PartnerRequest { PartnerId = partner.Id, RoomId = room.Id, RequestedBy = room.CreatedBy, RequestedDate = Day, RequestedTime = time,
            GroupSize = people, TotalBudget = 500, Status = status };
        db.PartnerRequests.Add(row);
        await db.SaveChangesAsync();
        return row.Id;
    }

    private static ApplicationUser Person()
    {
        var email = $"seats-{Guid.NewGuid():N}@example.test";
        return new ApplicationUser { FullName = "Seat test", UserName = email, Email = email };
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
