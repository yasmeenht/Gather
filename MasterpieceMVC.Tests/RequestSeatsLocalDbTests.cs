using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MasterpieceMVC.Tests;

[Collection(VotingLocalDbCollection.Name)]
public class RequestSeatsLocalDbTests(VotingLocalDbFixture database)
{
    [Fact]
    public async Task TwoGroupsCompeteForLastSeatsAndUndoReleasesOnlyTheWinningBooking()
    {
        await using var db = database.CreateContext();
        var owner = TestUser("owner");
        var date = PartnerVisibility.AmmanToday().AddDays(2);
        var time = new TimeOnly(17, 0);
        var partner = new Partner
        {
            Owner = owner, PartnerType = "activity", CityId = 1,
            Name = "Seat test partner", Email = owner.Email!, Phone = "0790000000",
            Application = new PartnerApplication
            {
                User = owner, PartnerType = "activity", Status = "approved", CityId = 1,
                OwnerName = owner.FullName, BusinessName = "Seat test partner", Email = owner.Email!,
                Phone = "0790000000", Area = "Test area", MapUrl = "https://example.test/map",
                Answers = "{}", ConsentedAt = DateTime.UtcNow, ReviewedAt = DateTime.UtcNow, ReviewedByUser = owner
            }
        };
        var session = new ActivitySession
        {
            Capacity = 4, SeatsBooked = 1, SessionDate = date, StartTime = time,
            Activity = new Activity
            {
                Listing = new Listing { Partner = partner, Kind = "activity" },
                Name = "Pottery", Category = "Workshop", DurationMinutes = 60, MinGroup = 1, MaxGroup = 4
            }
        };
        var requests = Enumerable.Range(1, 2).Select(index =>
        {
            var manager = TestUser($"manager-{index}");
            var room = new Room
            {
                CreatedByUser = manager, Name = $"Seat test room {index}", GatherType = "activity", Stage = "final",
                JoinCode = Guid.NewGuid().ToString("N")[..16], StartDate = date, EndDate = date
            };
            room.RoomMembers.Add(new RoomMember { User = manager, Role = "manager", Status = "joined", JoinedAt = DateTime.UtcNow });
            return new PartnerRequest
            {
                Partner = partner, Room = room, RequestedByUser = manager, Session = session,
                RequestedDate = date, RequestedTime = time, GroupSize = 3, TotalBudget = 30
            };
        }).ToArray();
        db.PartnerRequests.AddRange(requests);
        db.SessionBookings.Add(new SessionBooking { Session = session, GuestName = "Existing guest", Seats = 1 });
        await db.SaveChangesAsync();

        // Both transactions must read and stage the same three seats before either can save.
        var gate = new ConcurrentSeatSaves();
        await using var first = database.CreateContext(gate);
        await using var second = database.CreateContext(gate);
        var outcomes = await Task.WhenAll(
            new RequestService(first).MoveAsync(partner.Id, requests[0].Id, owner.Id, ReservationAction.Confirm, default),
            new RequestService(second).MoveAsync(partner.Id, requests[1].Id, owner.Id, ReservationAction.Confirm, default));

        var winner = Assert.Single(Enumerable.Range(0, 2), index => outcomes[index].Outcome == RoomOutcome.Ok);
        Assert.Equal(RoomResult.Invalid("Only 0 seats left."), outcomes[1 - winner]);

        var requestIds = requests.Select(row => row.Id).ToArray();
        var confirmed = Assert.Single(await db.PartnerRequests.AsNoTracking()
            .Where(row => requestIds.Contains(row.Id) && row.Status == "confirmed").ToListAsync());
        Assert.Equal(requests[winner].Id, confirmed.Id);
        Assert.Equal("new", await db.PartnerRequests.Where(row => row.Id == requests[1 - winner].Id)
            .Select(row => row.Status).SingleAsync());
        Assert.Equal(4, await db.ActivitySessions.Where(row => row.Id == session.Id).Select(row => row.SeatsBooked).SingleAsync());
        var booking = Assert.Single(await db.SessionBookings.AsNoTracking()
            .Where(row => row.SessionId == session.Id && row.RequestId != null).ToListAsync());
        Assert.Equal(confirmed.Id, booking.RequestId);
        Assert.Equal(3, booking.Seats);
        Assert.Null(booking.ReleasedAt);
        Assert.Equal(1, await db.Notifications.CountAsync(row => row.RequestId != null && requestIds.Contains(row.RequestId.Value)));

        var undoRace = new SeatVersionChanges(database, session.Id, times: 1);
        await using var undo = database.CreateContext(undoRace);
        var service = new RequestService(undo);
        Assert.Equal(RoomResult.Ok, await service.MoveAsync(partner.Id, confirmed.Id, owner.Id, ReservationAction.Cancel, default, "Closed for repairs."));
        Assert.Equal(2, undoRace.SaveAttempts);
        Assert.Equal(RoomOutcome.Invalid, (await service.MoveAsync(partner.Id, confirmed.Id, owner.Id, ReservationAction.Cancel, default, "Closed for repairs.")).Outcome);
        Assert.Equal(1, await db.ActivitySessions.Where(row => row.Id == session.Id).Select(row => row.SeatsBooked).SingleAsync());
        Assert.Equal("cancelled", await db.PartnerRequests.Where(row => row.Id == confirmed.Id).Select(row => row.Status).SingleAsync());
        var declined = Assert.Single((await new RequestService(db).ForRoomAsync(confirmed.RoomId, confirmed.RequestedBy, default))!);
        Assert.Equal("Closed for repairs.", declined.LatestReply);
        Assert.Equal(["confirmed", "cancelled"], await db.RequestEvents.Where(row => row.RequestId == confirmed.Id).OrderBy(row => row.Id).Select(row => row.ToStatus).ToListAsync());
        Assert.NotNull(await db.SessionBookings.Where(row => row.Id == booking.Id).Select(row => row.ReleasedAt).SingleAsync());
        Assert.Equal(1, await db.SessionBookings.CountAsync(row => row.SessionId == session.Id && row.ReleasedAt == null));
        Assert.Equal(2, await db.Notifications.CountAsync(row => row.RequestId != null && requestIds.Contains(row.RequestId.Value)));
        await CheckSecondVersionConflictAsync(requests[1 - winner].Id);
        await CheckWithdrawVersusConfirmAsync(requests[1 - winner], owner.Id, session.Id);
        await CheckCancelVersusConfirmAsync(requests[winner], owner.Id, session.Id);
        await CheckExpiryVersusWithdrawAsync(requests[winner]);
        await CheckTwoFirstVisitorsAsync(partner.Id);
    }

    /// <summary>The worker marks a request as expired while the group withdraws it. Only one of them may be written down.</summary>
    private async Task CheckExpiryVersusWithdrawAsync(PartnerRequest earlier)
    {
        await using var db = database.CreateContext();
        var pending = new PartnerRequest
        {
            RoomId = earlier.RoomId, PartnerId = earlier.PartnerId, RequestedBy = earlier.RequestedBy,
            RequestedDate = earlier.RequestedDate, RequestedTime = earlier.RequestedTime, GroupSize = 1, TotalBudget = 30
        };
        db.PartnerRequests.Add(pending);
        await db.SaveChangesAsync();

        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var dayAfter = pending.RequestedDate.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var tidy = new RequestExpiry(first).TidyAsync(dayAfter, default);
        var withdraw = new RequestService(second).WithdrawAsync(pending.RoomId, pending.Id, pending.RequestedBy, default);
        await Task.WhenAll(tidy, withdraw);

        var status = await db.PartnerRequests.AsNoTracking().Where(row => row.Id == pending.Id).Select(row => row.Status).SingleAsync();
        Assert.Equal(withdraw.Result.Outcome == RoomOutcome.Ok ? "withdrawn" : "expired", status);
        Assert.Equal([status], await db.RequestEvents.Where(row => row.RequestId == pending.Id && row.ToStatus != "new").Select(row => row.ToStatus).ToListAsync());
    }

    /// <summary>Two visitors open the page as the first ones of the day. Both are counted in one row.</summary>
    private async Task CheckTwoFirstVisitorsAsync(int partnerId)
    {
        using var memory = new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions());
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        await Task.WhenAll(new ViewCounter(first, memory).CountAsync(partnerId, null, "a", false, default),
            new ViewCounter(second, memory).CountAsync(partnerId, null, "b", true, default));
        await using var db = database.CreateContext();
        var day = Assert.Single(await db.PartnerDailyStats.Where(row => row.PartnerId == partnerId).ToListAsync());
        Assert.Equal((2, 1), (day.ProfileViews, day.ListingOpens));
    }

    /// <summary>The partner confirms in one tab and cancels the session in another. Nobody may keep a seat on a cancelled session.</summary>
    private async Task CheckCancelVersusConfirmAsync(PartnerRequest earlier, int ownerId, int sessionId)
    {
        await using var db = database.CreateContext();
        var pending = new PartnerRequest
        {
            RoomId = earlier.RoomId, PartnerId = earlier.PartnerId, RequestedBy = earlier.RequestedBy, SessionId = sessionId,
            RequestedDate = earlier.RequestedDate, RequestedTime = earlier.RequestedTime, GroupSize = 1, TotalBudget = 30
        };
        db.PartnerRequests.Add(pending);
        await db.SaveChangesAsync();

        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var hub = new HubService(second, null!, null!, null!, null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<HubService>.Instance);
        var outcomes = await Task.WhenAll(
            new RequestService(first).MoveAsync(pending.PartnerId, pending.Id, ownerId, ReservationAction.Confirm, default),
            hub.WriteAsync(pending.PartnerId, ownerId, partner => new SessionService(second).CancelAsync(partner, sessionId, "Closed.", null, default), default));
        Assert.Contains(outcomes, outcome => outcome.Outcome == RoomOutcome.Ok);

        var status = await db.PartnerRequests.AsNoTracking().Where(row => row.Id == pending.Id).Select(row => row.Status).SingleAsync();
        var session = await db.ActivitySessions.AsNoTracking().SingleAsync(row => row.Id == sessionId);
        var held = await db.SessionBookings.CountAsync(row => row.RequestId == pending.Id && row.ReleasedAt == null);
        if (outcomes[1].Outcome == RoomOutcome.Ok)
            Assert.Equal(("cancelled", 0, 0, false), (session.Status, session.SeatsBooked, held, status is "new" or "confirmed"));
        else
            Assert.Equal(("open", 1, "confirmed"), (session.Status, held, status));
    }

    private async Task CheckWithdrawVersusConfirmAsync(PartnerRequest pending, int ownerId, int sessionId)
    {
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var outcomes = await Task.WhenAll(
            new RequestService(first).WithdrawAsync(pending.RoomId, pending.Id, pending.RequestedBy, default),
            new RequestService(second).MoveAsync(pending.PartnerId, pending.Id, ownerId, ReservationAction.Confirm, default));
        Assert.Single(outcomes, outcome => outcome.Outcome == RoomOutcome.Ok);
        Assert.Single(outcomes, outcome => outcome.Outcome == RoomOutcome.Conflict);

        await using var check = database.CreateContext();
        bool withdrawn = outcomes[0].Outcome == RoomOutcome.Ok;
        Assert.Equal(withdrawn ? "withdrawn" : "confirmed", await check.PartnerRequests
            .Where(row => row.Id == pending.Id).Select(row => row.Status).SingleAsync());
        var reservation = Assert.Single((await new RequestService(check).ForRoomAsync(pending.RoomId, pending.RequestedBy, default))!);
        Assert.Equal(withdrawn, reservation.Status == "withdrawn");
        Assert.Equal(withdrawn ? 1 : 4, await check.ActivitySessions.Where(row => row.Id == sessionId)
            .Select(row => row.SeatsBooked).SingleAsync());
        Assert.Equal(withdrawn ? 0 : 1, await check.SessionBookings.CountAsync(row => row.RequestId == pending.Id && row.ReleasedAt == null));
        Assert.Equal(1, await check.Notifications.CountAsync(row => row.RequestId == pending.Id));
        Assert.Equal(RoomOutcome.Conflict,
            (await new RequestService(check).WithdrawAsync(pending.RoomId, pending.Id, pending.RequestedBy, default)).Outcome);
    }

    private async Task CheckSecondVersionConflictAsync(int requestId)
    {
        await using var db = database.CreateContext();
        var existing = await db.PartnerRequests.AsNoTracking()
            .SingleAsync(row => row.Id == requestId);
        await using var conflicting = database.CreateContext(new SeatVersionChanges(database, existing.SessionId!.Value, times: 2));
        var owner = await db.Partners.Where(row => row.Id == existing.PartnerId).Select(row => row.OwnerId).SingleAsync();
        var outcome = await new RequestService(conflicting)
            .MoveAsync(existing.PartnerId, existing.Id, owner, ReservationAction.Confirm, default);
        Assert.Equal(RoomResult.Conflict("Someone booked at the same time. Please check the seats again."), outcome);
        Assert.Equal("new", await db.PartnerRequests.Where(row => row.Id == existing.Id).Select(row => row.Status).SingleAsync());
        Assert.Equal(1, await db.ActivitySessions.Where(row => row.Id == existing.SessionId).Select(row => row.SeatsBooked).SingleAsync());
        Assert.False(await db.SessionBookings.AnyAsync(row => row.RequestId == existing.Id));
        Assert.False(await db.Notifications.AnyAsync(row => row.RequestId == existing.Id));
    }

    private static ApplicationUser TestUser(string role)
    {
        var email = $"{role}-{Guid.NewGuid():N}@example.test";
        return new ApplicationUser { FullName = role, UserName = email, Email = email };
    }

    private sealed class SeatVersionChanges(VotingLocalDbFixture database, int sessionId, int times) : SaveChangesInterceptor
    {
        public int SaveAttempts { get; private set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (++SaveAttempts <= times)
            {
                await using var parallel = database.CreateContext();
                await parallel.ActivitySessions.Where(row => row.Id == sessionId)
                    .ExecuteUpdateAsync(update => update.SetProperty(row => row.Capacity, row => row.Capacity), cancellationToken);
            }

            return result;
        }
    }

    private sealed class ConcurrentSeatSaves : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource bothReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref arrivals) == 2) bothReady.SetResult();
            await bothReady.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            return result;
        }
    }
}
