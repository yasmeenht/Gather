using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class PartnerLifecycleTests
{
    private static readonly DateOnly Today = PartnerVisibility.AmmanToday();

    [Theory]
    [InlineData("restaurant")]
    [InlineData("guide")]
    public async Task ReservationMustUseTheLockedSchedule(string partnerType)
    {
        using var scenario = new PlanningScenario();
        await scenario.SubmitAsync(Manager, Member, Third);
        await scenario.Db.Rooms.ExecuteUpdateAsync(row => row.SetProperty(r => r.Stage, "final"));
        int id = await PartnerAsync(scenario, partnerType);
        int place = await scenario.Db.Places.Select(p => p.Id).FirstAsync();
        int? guidePlace = null;
        if (partnerType == "guide")
        {
            var listing = new Listing { PartnerId = id, Kind = "guide_place", Moderation = "visible" };
            scenario.Db.Listings.Add(listing);
            await scenario.Db.SaveChangesAsync();
            scenario.Db.GuidePlaces.Add(new GuidePlace { ListingId = listing.Id, PartnerId = id, PlaceId = place });
            await scenario.Db.SaveChangesAsync();
            guidePlace = listing.Id;
        }

        MenuItem? dish = null;
        if (partnerType == "restaurant")
        {
            var category = new MenuCategory { PartnerId = id, Name = "Lunch" };
            dish = new MenuItem { PartnerId = id, Name = "Lunch", Category = category, Price = 27,
                Listing = new Listing { PartnerId = id, Kind = "menu_item" } };
            scenario.Db.MenuItems.Add(dish);
            await scenario.Db.SaveChangesAsync();
        }
        var time = new TimeOnly(14, 30);
        var input = new ReservationInput(id, Day, time, 3, null, null, guidePlace, null);
        var service = new RequestService(scenario.Db);
        Task<RoomResult> Send(ReservationInput request) => service.CreateAsync(scenario.Room.Id, Manager, request, default);
        Assert.Equal(RoomOutcome.Conflict, (await Send(input)).Outcome);

        scenario.Db.Recommendations.Add(new Recommendation
        {
            RoomId = scenario.Room.Id, Rank = 1, PlaceId = place, Title = "Locked place",
            IsFinal = true, PlannedDate = Day, PlannedTime = time, LockedBy = Manager, LockedAt = DateTime.UtcNow
        });
        await scenario.Db.SaveChangesAsync();
        Assert.Equal(RoomOutcome.Invalid, (await Send(input with { Date = Day.AddDays(1) })).Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await Send(input with { Time = time.AddMinutes(15) })).Outcome);
        Assert.Empty(await scenario.Db.PartnerRequests.ToListAsync());
        if (dish != null)
        {
            Assert.Equal(RoomOutcome.Conflict, (await Send(input)).Outcome);
            dish.Price = 20;
            await scenario.Db.SaveChangesAsync();
        }
        Assert.Equal(RoomResult.Ok, await Send(input));

        var saved = await scenario.Db.PartnerRequests.AsNoTracking().SingleAsync();
        var plan = await scenario.Db.Recommendations.AsNoTracking().SingleAsync();
        Assert.Equal(plan.PlannedDate, saved.RequestedDate);
        Assert.Equal(plan.PlannedTime, saved.RequestedTime);
        Assert.True(Assert.Single((await service.ForRoomAsync(scenario.Room.Id, Manager, default))!).CanWithdraw);
        Assert.False(Assert.Single((await service.ForRoomAsync(scenario.Room.Id, Third, default))!).CanWithdraw);
        Assert.Equal(RoomOutcome.Forbidden, (await service.WithdrawAsync(scenario.Room.Id, saved.Id, Third, default)).Outcome);

        var wrongTime = time.AddMinutes(10);
        await scenario.Db.PartnerRequests.ExecuteUpdateAsync(update => update.SetProperty(row => row.RequestedTime, wrongTime));
        scenario.Db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Invalid, (await service.MoveAsync(id, saved.Id, Member, ReservationAction.Confirm, default)).Outcome);
        if (dish is not null)
        {
            await scenario.Db.PartnerRequests.ExecuteUpdateAsync(update => update.SetProperty(row => row.RequestedTime, time));
            await scenario.Db.Partners.ExecuteUpdateAsync(update => update.SetProperty(row => row.MandatoryFeePerPerson, 6m));
            scenario.Db.ChangeTracker.Clear();
            var blocked = await service.MoveAsync(id, saved.Id, Member, ReservationAction.Confirm, default);
            Assert.Equal(RoomOutcome.Conflict, blocked.Outcome);
            Assert.Equal("new", (await scenario.Db.PartnerRequests.AsNoTracking().SingleAsync()).Status);
        }
        Assert.Equal(RoomResult.Ok, await service.MoveAsync(id, saved.Id, Member, ReservationAction.Decline, default, "We are closed."));
        var declined = Assert.Single((await service.ForRoomAsync(scenario.Room.Id, Manager, default))!);
        Assert.Equal("We are closed.", declined.LatestReply);
        Assert.False(declined.CanWithdraw);
        Assert.False(declined.Withdrawn);
    }

    [Fact]
    public async Task WithdrawnReservationsRemainDistinguishableAfterThePartnerReadsTheNotice()
    {
        using var scenario = new PlanningScenario();
        var partnerId = await PartnerAsync(scenario, "restaurant");
        var pending = new PartnerRequest { RoomId = scenario.Room.Id, PartnerId = partnerId,
            RequestedBy = Manager, RequestedDate = Day, GroupSize = 3, TotalBudget = 60m };
        scenario.Db.PartnerRequests.Add(pending);
        await scenario.Db.SaveChangesAsync();
        var service = new RequestService(scenario.Db);

        Assert.Equal(RoomResult.Ok, await service.WithdrawAsync(scenario.Room.Id, pending.Id, Manager, default));
        Assert.True(await new NotificationService(scenario.Db).ReadAsync(Member, null, default));
        var item = Assert.Single((await service.ForRoomAsync(scenario.Room.Id, Third, default))!);
        Assert.Equal("declined", item.Status);
        Assert.True(item.Withdrawn);
        Assert.False(item.CanWithdraw);
    }

    private static async Task<int> PartnerAsync(PlanningScenario s, string type, int owner = Member, bool subscribed = true)
    {
        var partner = new Partner
        {
            OwnerId = owner, PartnerType = type, IsPublished = true, Name = "Test partner",
            Application = new PartnerApplication { UserId = owner, Status = "approved", PartnerType = type }
        };
        if (subscribed)
            partner.PartnerSubscriptions.Add(new PartnerSubscription
            {
                Status = "active", PlanCode = "trial", StartsOn = Today.AddDays(-5), EndsOn = Today
            });
        s.Db.Partners.Add(partner);
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        return partner.Id;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ApprovalRechecksEligibilityAndLeavesBlockedRequestsPending(bool suspended)
    {
        using var s = new PlanningScenario();
        await AdministratorSettingsTests.MakeAdminAsync(s, Third);
        s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1, PartnerMonthlyPrice = 22 });
        int id = await PartnerAsync(s, "restaurant", subscribed: false);
        var service = new SubscriptionService(s.Db);
        Assert.True((await service.MineAsync(id, Member))!.State.CanTry);
        Assert.Null(await service.MineAsync(id, Manager));
        Assert.Equal(RoomResult.NotFound, await service.RequestAsync(id, Manager, "monthly", "test-ref", default));
        Assert.Equal(RoomOutcome.Invalid, (await service.RequestAsync(id, Member, "monthly", null, default)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.RequestAsync(id, Member, "monthly", "test-ref", default));
        s.Db.ChangeTracker.Clear();
        Assert.False((await service.MineAsync(id, Member))!.State.CanTry);
        var pending = await s.Db.PartnerSubscriptions.AsNoTracking().SingleAsync();
        Assert.Equal(22m, pending.Price);
        Assert.Equal(RoomOutcome.Forbidden, (await service.ActivateAsync(pending.Id, Member, default)).Outcome);
        if (suspended)
            await s.Db.Partners.ExecuteUpdateAsync(u => u.SetProperty(p => p.Status, "suspended"));
        else
            await s.Db.PartnerApplications.ExecuteUpdateAsync(u => u.SetProperty(p => p.Status, "rejected"));
        Assert.Equal(RoomOutcome.Conflict, (await service.ActivateAsync(pending.Id, Third, default)).Outcome);
        Assert.Equal("pending", (await s.Db.PartnerSubscriptions.SingleAsync()).Status);
        Assert.Empty(s.Db.Notifications);
        Assert.Equal(RoomResult.Ok, await service.RejectAsync(pending.Id, Third, "Ineligible partner", default));
        Assert.False((await service.MineAsync(id, Member))!.State.CanTry);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 0)]
    public async Task RenewalRespectsInclusiveExpiryAndPreservesHistory(int endOffset, int startOffset)
    {
        using var s = new PlanningScenario();
        await AdministratorSettingsTests.MakeAdminAsync(s, Third);
        s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1 });
        int id = await PartnerAsync(s, "restaurant");
        await s.Db.PartnerSubscriptions.ExecuteUpdateAsync(u => u.SetProperty(p => p.EndsOn, Today.AddDays(endOffset)));
        var service = new SubscriptionService(s.Db);
        Assert.Equal(endOffset == 0, await s.Db.Partners.AnyAsync(PartnerVisibility.IsVisible(Today)));
        Assert.Equal(RoomOutcome.Conflict, (await service.RequestAsync(id, Member, "trial", null, default)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.RequestAsync(id, Member, "yearly", "test-ref", default));
        int renewal = await s.Db.PartnerSubscriptions.Where(p => p.Status == "pending").Select(p => p.Id).SingleAsync();
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomResult.Ok, await service.ActivateAsync(renewal, Third, default));
        Assert.Equal(RoomOutcome.Conflict, (await service.ActivateAsync(renewal, Third, default)).Outcome);
        Assert.Equal(Today.AddDays(startOffset), (await s.Db.PartnerSubscriptions.SingleAsync(p => p.Id == renewal)).StartsOn);
        Assert.Equal(2, await s.Db.PartnerSubscriptions.CountAsync());
        Assert.Single(s.Db.Notifications);
    }

    [Fact]
    public async Task ActivityChecksOwnerCapacityAndSessionTimeBeforeBooking()
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member, Third);
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.Stage, "final").SetProperty(r => r.GatherType, "activity"));
        int id = await PartnerAsync(s, "activity");
        var session = new ActivitySession
        {
            SessionDate = Day, StartTime = new TimeOnly(14, 0), Capacity = 4, SeatsBooked = 1,
            Activity = new Activity
            {
                Listing = new Listing { PartnerId = id, Kind = "activity" },
                Name = "Pottery", DurationMinutes = 60, MinGroup = 2, MaxGroup = 4
            }
        };
        s.Db.ActivitySessions.Add(session);
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        s.Db.Cities.Add(new City { Id = 100, Name = "Amman", Region = "central" });
        await s.Db.SaveChangesAsync();
        await s.Db.Partners.ExecuteUpdateAsync(u => u.SetProperty(p => p.CityId, 100));
        var candidates = new CandidateService(s.Db);
        Assert.Single((await candidates.FindAsync(s.Room.Id))!.Candidates);
        await s.Db.Users.Where(u => u.Id == Member).ExecuteUpdateAsync(u => u.SetProperty(x => x.Email, "audit@gather.test"));
        Assert.Empty((await candidates.FindAsync(s.Room.Id))!.Candidates);
        await s.Db.Users.Where(u => u.Id == Member).ExecuteUpdateAsync(u => u.SetProperty(x => x.Email, "studio@example.test"));
        var service = new RequestService(s.Db);
        var input = new ReservationInput(id, Day, session.StartTime, 3, null, session.Id, null, null);
        Task<RoomResult> Send(short size) => service.CreateAsync(s.Room.Id, Manager, input with { GroupSize = size }, default);
        Assert.Equal(RoomOutcome.Forbidden, (await service.CreateAsync(s.Room.Id, Third, input, default)).Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await Send(1)).Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await Send(4)).Outcome);
        await s.Db.Partners.ExecuteUpdateAsync(u => u.SetProperty(p => p.AcceptGroups, false));
        Assert.Equal(RoomResult.NotFound, await Send(3));
        await s.Db.Partners.ExecuteUpdateAsync(u => u.SetProperty(p => p.AcceptGroups, true));
        await s.Db.Partners.ExecuteUpdateAsync(u => u.SetProperty(p => p.MaxGroup, (short)2));
        Assert.Equal(RoomOutcome.Invalid, (await Send(3)).Outcome);
        await s.Db.Partners.ExecuteUpdateAsync(u => u.SetProperty(p => p.MaxGroup, (short)4));
        Assert.Equal(RoomResult.Ok, await Send(3));
        Assert.Equal(RoomOutcome.Conflict, (await Send(3)).Outcome);
        var request = await s.Db.PartnerRequests.SingleAsync();
        s.Db.ChangeTracker.Clear();
        Task<RoomResult> Confirm(int user) => service.MoveAsync(id, request.Id, user, ReservationAction.Confirm, default);
        Assert.Equal(RoomResult.NotFound, await Confirm(Third));
        await s.Db.ActivitySessions.ExecuteUpdateAsync(u => u.SetProperty(a => a.StartTime, new TimeOnly(15, 0)));
        Assert.Equal(RoomOutcome.Invalid, (await Confirm(Member)).Outcome);
        Assert.Empty(s.Db.SessionBookings);
        s.Db.ChangeTracker.Clear();
        await s.Db.ActivitySessions.ExecuteUpdateAsync(u => u.SetProperty(a => a.StartTime, session.StartTime));
        Assert.Equal(RoomResult.Ok, await Confirm(Member));
        Assert.Equal(4, (await s.Db.ActivitySessions.SingleAsync()).SeatsBooked);
        Assert.Equal(RoomOutcome.Invalid, (await Confirm(Member)).Outcome);
        Assert.Single(s.Db.SessionBookings);
        Assert.Equal(RoomResult.Ok, await service.MoveAsync(id, request.Id, Member, ReservationAction.Undo, default));
        Assert.Equal(1, (await s.Db.ActivitySessions.SingleAsync()).SeatsBooked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BriefSkipsPausedPartnersAndOnlyManagerCanChooseOneCurrentOffer(bool revised)
    {
        using var s = new PlanningScenario();
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.GatherType, "other")
            .SetProperty(r => r.EventBudget, 500m).SetProperty(r => r.GuestCount, (short)10));
        int id = await PartnerAsync(s, "events");
        var city = new City { Name = "Amman", Region = "central" };
        s.Db.Cities.Add(city);
        await s.Db.SaveChangesAsync();
        int homeCity = city.Id;
        await s.Db.Partners.Where(p => p.Id == id).ExecuteUpdateAsync(u => u.SetProperty(p => p.CityId, homeCity));
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.CityId, homeCity));
        int other = await PartnerAsync(s, "events", Third);
        await s.Db.Partners.Where(p => p.Id == other).ExecuteUpdateAsync(u => u.SetProperty(p => p.CityId, homeCity));
        int paused = await PartnerAsync(s, "events", Manager);
        await s.Db.Partners.Where(p => p.Id == paused).ExecuteUpdateAsync(u => u.SetProperty(p => p.AcceptGroups, false));
        var service = new EventOfferService(s.Db);
        int room = s.Room.Id;
        Assert.Equal(RoomOutcome.Forbidden, (await service.SendBriefAsync(room, Member, default)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.SendBriefAsync(room, Manager, default));
        Assert.Equal(2, await s.Db.PartnerRequests.CountAsync());
        Assert.False(await s.Db.PartnerRequests.AnyAsync(r => r.PartnerId == paused));
        int request = (await s.Db.PartnerRequests.SingleAsync(r => r.PartnerId == id)).Id;
        var package = new EventPackage { PartnerId = id, Title = "Venue", Price = 100 };
        var extra = new EventFeature { PartnerId = id, Name = "Tea", Price = 2, Unit = "per_guest" };
        s.Db.AddRange(package, extra);
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        var input = new EventOfferInput([new("package", package.Id, 1, null), new("feature", extra.Id, 2, null)]);
        Assert.Equal(RoomResult.NotFound, await service.SaveOfferAsync(id, request, Third, input, default));
        Assert.Equal(RoomResult.Ok, await service.SaveOfferAsync(id, request, Member, input, default));
        Assert.Equal(140m, (await s.Db.PartnerRequests.SingleAsync(r => r.Id == request)).OfferTotal);
        s.Db.ChangeTracker.Clear();
        var managerOffer = Assert.Single((await service.GetAsync(room, Manager, default))!.Offers);
        Assert.True(managerOffer.CanAccept);
        Assert.True(managerOffer.CanRequestChanges);
        Assert.False(Assert.Single((await service.GetAsync(room, Member, default))!.Offers).CanAccept);
        Task<RoomResult> Accept(int user) => service.AcceptAsync(room, request, user, default);
        Assert.Equal(RoomResult.Ok, await service.SaveCoverageAsync(id, Member, [], default));
        Assert.False(Assert.Single((await service.GetAsync(room, Manager, default))!.Offers).CanAccept);
        Assert.Equal(RoomOutcome.Conflict, (await Accept(Manager)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.SaveCoverageAsync(id, Member, [homeCity], default));
        Assert.Equal(RoomOutcome.Forbidden, (await Accept(Member)).Outcome);
        await s.Db.Partners.Where(p => p.Id == id).ExecuteUpdateAsync(u => u.SetProperty(p => p.Status, "suspended"));
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Forbidden, (await service.SaveCoverageAsync(id, Member, [], default)).Outcome);
        var blocked = await service.GetAsync(room, Manager, default);
        Assert.False(blocked!.CanRequestChanges);
        Assert.False(Assert.Single(blocked.Offers).CanAccept);
        Assert.Equal(RoomOutcome.Invalid, (await Accept(Manager)).Outcome);
        s.Db.ChangeTracker.Clear();
        await s.Db.Partners.Where(p => p.Id == id).ExecuteUpdateAsync(u => u.SetProperty(p => p.Status, "active"));
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.GuestCount, (short)12));
        Assert.Equal(RoomOutcome.Invalid, (await Accept(Manager)).Outcome);
        s.Db.ChangeTracker.Clear();
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.GuestCount, (short)10));
        if (revised)
        {
            var revision = new EventOfferInput([new("package", package.Id, 1, null)]);
            Assert.Equal(RoomResult.Ok, await service.SaveOfferAsync(id, request, Member, revision, default));
            s.Db.ChangeTracker.Clear();
            int notices = await s.Db.Notifications.CountAsync();
            Assert.Equal(RoomOutcome.Conflict, (await Accept(Manager)).Outcome);
            Assert.Equal(RoomOutcome.Conflict, (await service.AcceptAsync(room, request, Manager, default, managerOffer.Version)).Outcome);
            Assert.Equal(notices, await s.Db.Notifications.CountAsync());
            Assert.Equal("prefs", (await s.Db.Rooms.AsNoTracking().SingleAsync()).Stage);
            Assert.False(await s.Db.PartnerRequests.AnyAsync(r => r.Status == "declined" || r.Status == "confirmed"));
            var latest = Assert.Single((await service.GetAsync(room, Manager, default))!.Offers);
            Assert.Equal(100m, latest.Total);
            Assert.Equal(RoomResult.Ok, await service.AcceptAsync(room, request, Manager, default, latest.Version));
        }
        else
        {
            Assert.Equal(RoomResult.Ok, await Accept(Manager));
        }
        Assert.Equal(RoomOutcome.Conflict, (await Accept(Manager)).Outcome);
        Assert.Equal("declined", (await s.Db.PartnerRequests.SingleAsync(r => r.PartnerId == other)).Status);
        Assert.Equal("confirmed", (await s.Db.PartnerRequests.SingleAsync(r => r.Id == request)).Status);
        Assert.Equal("final", (await s.Db.Rooms.SingleAsync()).Stage);
        Assert.False(Assert.Single((await service.GetAsync(room, Manager, default))!.Offers).CanAccept);

        var notified = await s.Db.Notifications.Where(n => n.RoomId == room && n.Kind == "plan_locked")
            .OrderBy(n => n.UserId).Select(n => n.UserId).ToListAsync();
        Assert.Equal(new[] { Member, Third }, notified);

        // The accepted offer becomes the plan's facts: share message and calendar for event rooms too.
        var briefs = new PlanBriefService(s.Db, s.Rooms, new AiTextClient(new AiChatClient(new HttpClient()),
            Microsoft.Extensions.Options.Options.Create(new AiOptions { Enabled = false })), Links, new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()));
        var facts = await briefs.FactsAsync(room, Member);
        Assert.Equal(revised ? 100m : 140m, facts!.Total);
        Assert.Null(facts.Time);
        Assert.Null(facts.PricePerPerson);
    }

    [Theory]
    [InlineData("activity")]
    [InlineData("restaurant")]
    public async Task FirstPublicationRequiresOneValidOpenDay(string type)
    {
        using var s = new PlanningScenario();
        int id = await PartnerAsync(s, type);
        var partner = await s.Db.Partners.SingleAsync();
        partner.IsPublished = false;
        partner.Description = "Our neighbourhood studio offers small group workshops.";
        for (int i = 0; i < 3; i++)
            s.Db.GalleryPhotos.Add(new GalleryPhoto { PartnerId = id, Scene = "studio" });
        if (type == "activity")
            s.Db.Activities.Add(new Activity { Listing = new Listing { PartnerId = id, Kind = "activity" } });
        var hours = new PartnerHour { PartnerId = id, Weekday = 1, IsClosed = true };
        s.Db.PartnerHours.Add(hours);
        await s.Db.SaveChangesAsync();
        var hub = new HubService(s.Db, null!, null!, null!, null!, null!, null!);
        Assert.Contains("opening", (await hub.PublishAsync(partner, default)).Message);
        Assert.False(partner.IsPublished);
        hours.IsClosed = false;
        hours.OpensAt = new TimeOnly(9, 0);
        hours.ClosesAt = new TimeOnly(17, 0);
        await s.Db.SaveChangesAsync();
        var result = await hub.PublishAsync(partner, default);
        if (type == "activity") Assert.Equal(RoomResult.Ok, result);
        else Assert.Contains("listings", result.Message); // A restaurant still needs its menu.
    }

    [Fact]
    public async Task AuditBusinessesCannotReceiveNewReservationsOrPrivateBriefs()
    {
        using var s = new PlanningScenario();
        int restaurant = await PartnerAsync(s, "restaurant");
        await PartnerAsync(s, "events", Third);
        await s.Db.Users.Where(u => u.Id != Manager).ExecuteUpdateAsync(u => u.SetProperty(x => x.Email, "audit@GATHER.TEST"));
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.Stage, "final"));
        var input = new ReservationInput(restaurant, Day, new TimeOnly(14, 0), 3, null, null, null, null);
        Assert.Equal(RoomResult.NotFound, await new RequestService(s.Db).CreateAsync(s.Room.Id, Manager, input, default));
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.GatherType, "other").SetProperty(r => r.Stage, "setup")
            .SetProperty(r => r.EventBudget, 500m).SetProperty(r => r.GuestCount, (short)10));
        var result = await new EventOfferService(s.Db).SendBriefAsync(s.Room.Id, Manager, default);
        Assert.Equal(RoomOutcome.Invalid, result.Outcome);
        Assert.Empty(s.Db.PartnerRequests);
        Assert.Equal(2, await s.Db.Partners.CountAsync());
    }

    [Fact]
    public async Task ApprovalCreatesOneUnpublishedWorkspaceAndTrialRequiresSeparateReview()
    {
        using var s = new PlanningScenario();
        await AdministratorSettingsTests.MakeAdminAsync(s, Third);
        s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1 });
        var application = new PartnerApplication
        {
            UserId = Member, BusinessName = "Studio", PartnerType = "activity", Answers = "{}"
        };
        s.Db.PartnerApplications.Add(application);
        await s.Db.SaveChangesAsync();
        var service = new PartnerApplicationService(s.Db, null!, null!);
        Task<RoomResult> Approve(int user) => service.DecideAsync(application.Id, user, true, null, default);
        Assert.Equal(RoomOutcome.Forbidden, (await Approve(Member)).Outcome);
        Assert.Equal(RoomResult.Ok, await Approve(Third));
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomResult.Ok, await Approve(Third));
        var partner = await s.Db.Partners.SingleAsync();
        Assert.Equal(Member, partner.OwnerId);
        Assert.False(partner.IsPublished);
        Assert.Empty(s.Db.PartnerSubscriptions);
        var subscriptions = new SubscriptionService(s.Db);
        Assert.Equal(RoomResult.Ok, await subscriptions.RequestAsync(partner.Id, Member, "trial", null, default));
        var trial = await s.Db.PartnerSubscriptions.SingleAsync();
        Assert.Equal("pending", trial.Status);
        Assert.Equal(0m, trial.Price);
        Assert.Equal(RoomOutcome.Conflict, (await subscriptions.RequestAsync(partner.Id, Member, "trial", null, default)).Outcome);
        Assert.Equal(RoomResult.Ok, await subscriptions.ActivateAsync(trial.Id, Third, default));
        Assert.False(await s.Db.Partners.AnyAsync(PartnerVisibility.IsVisible(Today)));
    }
}
