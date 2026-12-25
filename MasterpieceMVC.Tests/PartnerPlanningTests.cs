using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>The daily work of a partner: expiry, blocked days, the request list, the calendar, notifications and view counting.</summary>
public class PartnerPlanningTests
{
    private static readonly DateOnly Today = PartnerVisibility.AmmanToday();

    [Theory]
    [InlineData("new", -1, null, true)]
    [InlineData("in_progress", -1, "10:00", true)]
    [InlineData("new", 0, null, false)]
    [InlineData("new", 0, "11:59", true)]
    [InlineData("new", 0, "12:00", false)]
    [InlineData("new", 1, "08:00", false)]
    [InlineData("confirmed", -1, "10:00", false)]
    [InlineData("declined", -1, null, false)]
    public async Task TheExpiryRuleIsTheSameInCodeAndInTheDatabase(string status, int days, string? time, bool over)
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s);
        var noon = Today.ToDateTime(new TimeOnly(12, 0));
        var clock = time is null ? (TimeOnly?)null : TimeOnly.Parse(time);
        await AddAsync(s, partner, status, Today.AddDays(days), 4, clock);
        Assert.Equal(over, RequestExpiry.IsOver(status, Today.AddDays(days), clock, noon));
        Assert.Equal(over, await s.Db.PartnerRequests.AnyAsync(RequestExpiry.Over(noon)));
        Assert.Equal(!over && RequestStatus.IsPending(status), await s.Db.PartnerRequests.AnyAsync(RequestExpiry.Waiting(noon)));
    }

    [Fact]
    public async Task AnExpiredRequestIsWrittenDownOnceAndBothSidesAreTold()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s);
        var late = await AddAsync(s, partner, RequestStatus.New, Today.AddDays(-1), 4);
        await AddAsync(s, partner, RequestStatus.Confirmed, Today.AddDays(-1), 4);
        await AddAsync(s, partner, RequestStatus.New, Today.AddDays(3), 4);
        var service = new RequestService(s.Db);

        // Before the worker ran, nobody can answer it any more.
        Assert.NotEqual(RoomOutcome.Ok, (await service.MoveAsync(partner.Id, late, Member, ReservationAction.Confirm, default)).Outcome);
        Assert.NotEqual(RoomOutcome.Ok, (await service.WithdrawAsync(s.Room.Id, late, Manager, default)).Outcome);

        var expiry = new RequestExpiry(s.Db);
        Assert.Equal(1, await expiry.TidyAsync(PartnerVisibility.AmmanNow(), default));
        Assert.Equal(0, await expiry.TidyAsync(PartnerVisibility.AmmanNow(), default));
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RequestStatus.Expired, (await s.Db.PartnerRequests.SingleAsync(row => row.Id == late)).Status);
        var line = await s.Db.RequestEvents.SingleAsync(row => row.RequestId == late && row.ToStatus == RequestStatus.Expired);
        Assert.Equal(("system", (int?)null), (line.Side, line.ActorId));
        Assert.Equal([Manager, Member], await s.Db.Notifications.Where(row => row.RequestId == late).Select(row => row.UserId).Order().ToListAsync());
    }

    [Fact]
    public async Task ListTabsSearchOrderAndPagesComeFromTheDatabase()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s);
        var other = await PartnerAsync(s);
        for (short people = 1; people <= RequestListService.PageSize + 2; people++) await AddAsync(s, partner, RequestStatus.New, Today.AddDays(people), people);
        await AddAsync(s, partner, RequestStatus.New, Today.AddDays(-2), 30);
        await AddAsync(s, partner, RequestStatus.Confirmed, Today.AddDays(5), 7, note: "Birthday 100%");
        await AddAsync(s, partner, RequestStatus.Confirmed, Today.AddDays(-5), 8);
        await AddAsync(s, partner, RequestStatus.Declined, Today.AddDays(5), 9);
        await AddAsync(s, other, RequestStatus.New, Today.AddDays(5), 50);
        var lists = Lists(s);

        var first = await lists.ListAsync(partner, new RequestFilter { Sort = "size" }, default);
        Assert.Equal(("waiting", RequestListService.PageSize, 2), (first.Filter.View, first.Rows.Count, first.Pages));
        Assert.Equal(RequestListService.PageSize + 2, first.Rows[0].People);
        Assert.Equal([14, 1, 1, 2, 18], RequestFilter.Views.Select(view => first.Counts[view.Id]));

        var last = await lists.ListAsync(partner, new RequestFilter { View = "waiting", Sort = "size", Page = 99 }, default);
        Assert.Equal((2, 2), (last.Filter.Page, last.Rows.Count));
        Assert.Empty(first.Rows.Select(row => row.Id).Intersect(last.Rows.Select(row => row.Id)));

        var ended = await lists.ListAsync(partner, new RequestFilter { View = "ended" }, default);
        Assert.Contains(ended.Rows, row => row.People == 30 && row.Status == RequestStatus.Expired);
        Assert.Equal(7, Assert.Single((await lists.ListAsync(partner, new RequestFilter { View = "all", Q = " Birthday 100% " }, default)).Rows).People);
        Assert.Empty((await lists.ListAsync(partner, new RequestFilter { View = "all", Q = "nobody" }, default)).Rows);
    }

    [Fact]
    public async Task ARequestPageBelongsToItsPartnerAndReadsTheMessages()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s);
        var other = await PartnerAsync(s);
        var id = await AddAsync(s, partner, RequestStatus.New, Today.AddDays(4), 5);
        s.Db.RequestMessages.Add(new RequestMessage { RequestId = id, SenderId = Manager, Side = "group", Body = "Is there parking?" });
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        var lists = Lists(s);

        Assert.Null(await lists.PageAsync(other, id, default));
        Assert.Null(await s.Db.RequestMessages.Select(row => row.ReadAt).SingleAsync());
        Assert.True((await lists.ListAsync(partner, new RequestFilter(), default)).Rows[0].Unread);

        var page = (await lists.PageAsync(partner, id, default))!;
        Assert.True(page.CanAnswer);
        Assert.Contains(page.Thread, line => line is { Side: "group", Text: "Is there parking?" });
        Assert.False((await lists.ListAsync(partner, new RequestFilter(), default)).Rows[0].Unread);
    }

    [Fact]
    public async Task ABlockedDayRefusesNewBookingsButKeepsConfirmedOnes()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s);
        var day = Today.AddDays(6);
        var pending = await AddAsync(s, partner, RequestStatus.New, day, 4);
        await AddAsync(s, partner, RequestStatus.Confirmed, day, 9);
        var calendar = new PartnerCalendarService(s.Db);

        Assert.Equal(RoomOutcome.Invalid, (await calendar.BlockAsync(partner.Id, Today.AddDays(-1), null, null, default)).Result.Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await calendar.BlockAsync(partner.Id, day, day.AddDays(-1), null, default)).Result.Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await calendar.BlockAsync(partner.Id, day, day.AddDays(200), null, default)).Result.Outcome);
        var (result, done) = await calendar.BlockAsync(partner.Id, day, day.AddDays(1), "Wedding", default);
        await s.Db.SaveChangesAsync();
        Assert.Equal(RoomResult.Ok, result);
        Assert.Contains("1 confirmed booking stays", done);
        // Blocking the same days again changes nothing and does not fail.
        Assert.Equal(RoomResult.Ok, (await calendar.BlockAsync(partner.Id, day, day.AddDays(1), null, default)).Result);
        await s.Db.SaveChangesAsync();
        Assert.Equal(2, await s.Db.PartnerClosedDays.CountAsync());
        s.Db.ChangeTracker.Clear();

        var month = await calendar.MonthAsync(partner, null, day, default);
        Assert.Equal((true, "Wedding", 1, 9, 1), (month.Day.Blocked, month.Day.Note, month.Day.Bookings, month.Day.People, month.Day.Waiting));
        Assert.Equal(0, month.Days.Count % 7);

        Assert.NotEqual(RoomOutcome.Ok, (await new RequestService(s.Db).MoveAsync(partner.Id, pending, Member, ReservationAction.Confirm, default)).Outcome);
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RequestStatus.New, (await s.Db.PartnerRequests.AsNoTracking().SingleAsync(row => row.Id == pending)).Status);
        await calendar.OpenAsync(partner.Id, day, default);
        await s.Db.SaveChangesAsync();
        Assert.Equal(day.AddDays(1), (await s.Db.PartnerClosedDays.SingleAsync()).ClosedOn);
    }

    [Fact]
    public async Task TheNotificationPageShowsOnlyThisPartnersNotices()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s);
        s.Db.Notifications.AddRange(
            new Notification { UserId = Member, PartnerId = partner.Id, Kind = "request_status", Title = "Mine" },
            new Notification { UserId = Member, Kind = "invite", Title = "As a member" },
            new Notification { UserId = Manager, PartnerId = partner.Id, Kind = "request_status", Title = "Somebody else's" });
        await s.Db.SaveChangesAsync();
        var service = new NotificationService(s.Db);
        var page = await service.PartnerPageAsync(Member, partner.Id, 5, default);
        Assert.Equal(("Mine", 1, 1), (Assert.Single(page.Items).Title, page.Unread, page.Page));
        Assert.Null(await service.LinkAsync(Third, page.Items[0].Id, default));
        await service.ReadAllOfPartnerAsync(Member, partner.Id, default);
        Assert.Equal(2, await s.Db.Notifications.CountAsync(row => row.ReadAt == null));
    }

    [Fact]
    public async Task AVisitorCountsOnceADayAndTheOwnerNever()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s);
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var views = new ViewCounter(s.Db, memory);
        await views.CountAsync(partner.Id, Member, "x", true, default);
        Assert.Empty(await s.Db.PartnerDailyStats.ToListAsync());
        await views.CountAsync(partner.Id, Third, "x", false, default);
        await views.CountAsync(partner.Id, Third, "y", false, default);
        await views.CountAsync(partner.Id, null, "x", false, default);
        await views.CountAsync(partner.Id, null, "x", true, default);
        var day = await s.Db.PartnerDailyStats.AsNoTracking().SingleAsync();
        Assert.Equal((Today, 2, 1), (day.StatDate, day.ProfileViews, day.ListingOpens));
    }

    private static RequestListService Lists(PlanningScenario s) => new(s.Db, new RequestService(s.Db), new ConversationService(s.Db));

    private static async Task<Partner> PartnerAsync(PlanningScenario s)
    {
        var partner = new Partner
        {
            OwnerId = Member, PartnerType = "restaurant", IsPublished = true, Name = "Sufra",
            Application = new PartnerApplication { UserId = Member, Status = "approved", PartnerType = "restaurant" }
        };
        s.Db.Partners.Add(partner);
        await s.Db.SaveChangesAsync();
        return partner;
    }

    private static async Task<int> AddAsync(PlanningScenario s, Partner partner, string status, DateOnly date, short people, TimeOnly? time = null, string? note = null)
    {
        var row = new PartnerRequest { RoomId = s.Room.Id, PartnerId = partner.Id, RequestedBy = Manager, Intent = "reservation",
            Status = status, RequestedDate = date, RequestedTime = time, GroupSize = people, TotalBudget = 100, Note = note };
        s.Db.PartnerRequests.Add(row);
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        return row.Id;
    }
}
