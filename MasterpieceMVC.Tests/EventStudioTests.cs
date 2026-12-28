using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Events;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>The Event Studio rules: turns, prices, approval, the budget and the end. The customer is the room manager.</summary>
public class EventStudioTests
{
    private const int Organiser = Member, Rival = Third;

    [Fact]
    public async Task TheCustomerAsksChosenOrganisersAndOnlyFreeOnesCanBeAsked()
    {
        using var t = await Table.LaidAsync(open: false);
        var paused = await t.PartnerAsync(await SecondPerson.AddUserAsync(t.Db));
        await t.Db.Partners.Where(row => row.Id == paused).ExecuteUpdateAsync(set => set.SetProperty(row => row.AcceptGroups, false));
        Assert.Equal(RoomOutcome.NotFound, (await t.Briefs.SendAsync(t.Room, Organiser, [t.First], default)).Result.Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await t.Briefs.SendAsync(t.Room, Manager, [], default)).Result.Outcome);
        Assert.Equal((RoomResult.Ok, 1), await t.Briefs.SendAsync(t.Room, Manager, [t.First, paused], default));
        Assert.Equal((RoomResult.Ok, 1), await t.Briefs.SendAsync(t.Room, Manager, [t.First, t.Second], default));     // the first one is not asked twice
        Assert.Equal([t.First, t.Second], await t.Db.PartnerRequests.OrderBy(row => row.PartnerId).Select(row => row.PartnerId).ToListAsync());
        Assert.Equal(RoomOutcome.Conflict, (await t.Briefs.SendAsync(t.Room, Manager, [t.First], default)).Result.Outcome);
    }

    [Fact]
    public async Task AStudioOpensOnlyAfterTheOrganiserAcceptedAndOnlyForTheCustomer()
    {
        using var t = await Table.LaidAsync(open: false);
        await t.Briefs.SendAsync(t.Room, Manager, [t.First], default);
        t.Request = await t.Db.PartnerRequests.Select(row => row.Id).SingleAsync();
        t.Clear();
        Assert.Equal(RoomOutcome.Invalid, (await t.Studio.OpenAsync(t.Request, Manager, default)).Outcome);
        Assert.Equal(RoomResult.NotFound, await t.Briefs.AcceptAsync(t.Request, Rival, default));
        Assert.Equal(RoomResult.Ok, await t.Briefs.AcceptAsync(t.Request, Organiser, default));
        t.Clear();
        Assert.Equal(RoomResult.NotFound, await t.Studio.OpenAsync(t.Request, Organiser, default));
        Assert.Equal(RoomResult.Ok, await t.Studio.OpenAsync(t.Request, Manager, default));
        Assert.Equal(EventStudio.Organiser, (await t.StudioRowAsync()).Turn);
    }

    [Fact]
    public async Task OnlyTheSideWhoseTurnItIsCanSendAndStrangersFindNothing()
    {
        using var t = await Table.LaidAsync();
        Assert.Equal(RoomOutcome.Conflict, (await t.SendAsync(Manager, 0, t.Basket(chairs: 10))).Outcome);
        Assert.Equal(RoomResult.NotFound, await t.SendAsync(Rival, 0, t.Basket(chairs: 10)));
        Assert.Equal(RoomResult.Ok, await t.SendAsync(Organiser, 0, t.Basket(chairs: 10)));
        Assert.Equal(RoomOutcome.Conflict, (await t.SendAsync(Organiser, 1, t.Basket(chairs: 11))).Outcome);
        Assert.Equal(RoomOutcome.Conflict, (await t.SendAsync(Manager, 0, t.Basket(chairs: 11))).Outcome);       // read an old version
        Assert.Equal(RoomResult.Ok, await t.SendAsync(Manager, 1, t.Basket(chairs: 11)));
        Assert.Equal([1, 2], await t.Db.EventProposals.OrderBy(row => row.Version).Select(row => row.Version).ToListAsync());
        Assert.Equal(1, await t.Db.OfferItems.CountAsync(row => row.Version == 1 && row.SourceId == t.Chair && row.Quantity == 10));   // the old version stays
    }

    [Fact]
    public async Task TheServerCountsThePriceAndACustomerKeepsPromisedPrices()
    {
        using var t = await Table.LaidAsync();
        await t.SendAsync(Organiser, 0, t.Basket(chairs: 10, tea: 1));
        Assert.Equal(10 * 2 + 3 * 10 + 40, (await t.ProposalAsync(1)).Total);       // chairs, tea for ten guests, delivery
        await t.Db.EventFeatures.ExecuteUpdateAsync(set => set.SetProperty(row => row.Price, row => row.Price * 2));
        t.Clear();
        Assert.Equal(RoomResult.Ok, await t.SendAsync(Manager, 1, t.Basket(chairs: 12, tea: 1)));
        Assert.Equal(12 * 2 + 3 * 10 + 40, (await t.ProposalAsync(2)).Total);
        Assert.Equal(RoomResult.Ok, await t.SendAsync(Organiser, 2, t.Basket(chairs: 12, tea: 1)));      // the organiser renews with today's prices
        Assert.Equal(2 * (12 * 2 + 3 * 10 + 40), (await t.ProposalAsync(3)).Total);
    }

    [Fact]
    public async Task ANewVersionClearsTheApprovalsAndOnlyTheCustomerConfirms()
    {
        using var t = await Table.LaidAsync();
        await t.SendAsync(Organiser, 0, t.Basket(chairs: 10));
        await t.SendAsync(Manager, 1, t.Basket(chairs: 12));
        var second = await t.ProposalAsync(2);
        Assert.Null(second.OrganiserApprovedAt);
        Assert.NotNull(second.CustomerApprovedAt);
        Assert.Equal(RoomOutcome.Conflict, (await t.ConfirmAsync(Manager, 2)).Outcome);
        Assert.Equal(RoomResult.NotFound, await t.Studio.ApproveAsync(t.Request, Manager, 2, default));
        t.Clear();
        Assert.Equal(RoomOutcome.Conflict, (await t.Studio.ApproveAsync(t.Request, Organiser, 1, default)).Outcome);
        t.Clear();
        Assert.Equal(RoomResult.Ok, await t.Studio.ApproveAsync(t.Request, Organiser, 2, default));
        Assert.Equal("setup", await t.StageAsync());                                                   // the organiser's yes confirms nothing
        Assert.Equal(RoomResult.NotFound, await t.ConfirmAsync(Organiser, 2));
        Assert.Equal(RoomOutcome.Conflict, (await t.ConfirmAsync(Manager, 1)).Outcome);
        Assert.Equal(RoomResult.Ok, await t.ConfirmAsync(Manager, 2));
        Assert.Equal("final", await t.StageAsync());
        Assert.Equal(RoomOutcome.Invalid, (await t.SendAsync(Organiser, 2, t.Basket(chairs: 1))).Outcome);
        Assert.Equal(RoomOutcome.Conflict, (await t.ConfirmAsync(Manager, 2)).Outcome);
    }

    [Fact]
    public async Task AboveTheBudgetNeedsAYesToTheExactExtraAmount()
    {
        using var t = await Table.LaidAsync();
        await t.Db.PartnerRequests.ExecuteUpdateAsync(set => set.SetProperty(row => row.TotalBudget, 50m));
        await t.SendAsync(Organiser, 0, t.Basket(chairs: 10));                                          // 60
        Assert.Contains("10 JD above", (await t.ConfirmAsync(Manager, 1)).Message);
        Assert.Equal(RoomOutcome.Invalid, (await t.ConfirmAsync(Manager, 1, 5)).Outcome);
        Assert.Equal(RoomResult.Ok, await t.ConfirmAsync(Manager, 1, 10));
        Assert.Equal(10m, (await t.ProposalAsync(1)).ExtraAccepted);
        Assert.Equal(50m, await t.Db.PartnerRequests.Select(row => row.TotalBudget).SingleAsync());       // the first budget stays visible
    }

    [Fact]
    public async Task ConfirmingClosesTheOtherStudiosAndTellsThem()
    {
        using var t = await Table.LaidAsync();
        await t.Briefs.SendAsync(t.Room, Manager, [t.Second], default);
        t.Clear();
        await t.SendAsync(Organiser, 0, t.Basket(chairs: 10));
        Assert.Equal(RoomResult.Ok, await t.ConfirmAsync(Manager, 1));
        Assert.Equal(RequestStatus.Closed, await t.Db.PartnerRequests.Where(row => row.PartnerId == t.Second).Select(row => row.Status).SingleAsync());
        var news = await t.Db.Notifications.SingleAsync(row => row.PartnerId == t.Second && row.Title == "The customer chose another organiser");
        Assert.Equal((Rival, "Test event"), (news.UserId, news.Detail));                                 // no name and no price of the winner
        Assert.Equal(RoomOutcome.Conflict, (await t.Briefs.AcceptAsync(await t.Db.PartnerRequests.Where(row => row.PartnerId == t.Second).Select(row => row.Id).SingleAsync(), Rival, default)).Outcome);
    }

    [Fact]
    public async Task AStartedDraftStopsTheOtherSideFromTakingTheTurnBack()
    {
        using var t = await Table.LaidAsync();
        await t.SendAsync(Organiser, 0, t.Basket(chairs: 10));
        Assert.Equal(RoomResult.Ok, await t.Studio.TakeBackAsync(t.Request, Organiser, 1, default));
        Assert.Null((await t.ProposalAsync(1)).OrganiserApprovedAt);
        t.Clear();
        Assert.Equal(RoomOutcome.Invalid, (await t.Studio.TakeBackAsync(t.Request, Manager, 1, default)).Outcome);       // it was never the customer's
        Assert.Equal(RoomOutcome.Conflict, (await t.ConfirmAsync(Manager, 1)).Outcome);
        Assert.Equal(RoomResult.Ok, await t.SendAsync(Organiser, 1, t.Basket(chairs: 10)));

        var kept = await t.Studio.KeepAsync(t.Request, Manager, 2, t.Basket(chairs: 40), default);
        Assert.Equal(40 * 2 + 40, kept.Basket!.Total);
        t.Clear();
        Assert.Equal(RoomOutcome.Conflict, (await t.Studio.TakeBackAsync(t.Request, Organiser, 2, default)).Outcome);
    }

    [Fact]
    public async Task OpeningTheStudioReadsItsNoticesForThatPersonOnly()
    {
        using var t = await Table.LaidAsync();
        await t.SendAsync(Organiser, 0, t.Basket(chairs: 10));
        Assert.True(await t.Db.Notifications.AnyAsync(row => row.UserId == Manager && row.RequestId == t.Request && row.ReadAt == null));
        var organiserHas = await t.Db.Notifications.CountAsync(row => row.UserId == Organiser && row.ReadAt == null);
        var talk = new ConversationService(t.Db);
        Assert.Null(await talk.OpenAsync(t.Request, Rival, default));
        await talk.OpenAsync(t.Request, Manager, default);
        Assert.False(await t.Db.Notifications.AnyAsync(row => row.UserId == Manager && row.RequestId == t.Request && row.ReadAt == null));
        Assert.Equal(organiserHas, await t.Db.Notifications.CountAsync(row => row.UserId == Organiser && row.ReadAt == null));
        Assert.True(await talk.HasStudioAsync(t.Request, default));
        Assert.Empty((await talk.ThreadsAsync(t.Room, Manager, default))!);       // its talk is in the studio, not in Messages
    }

    [Fact]
    public async Task StockIsPromisedOnlyWhenAnEventIsConfirmed()
    {
        using var t = await Table.LaidAsync();
        Assert.Contains("Only 50", (await t.SendAsync(Organiser, 0, t.Basket(chairs: 51))).Message);
        await t.SendAsync(Organiser, 0, t.Basket(chairs: 50));
        var baskets = new StudioBasket(t.Db);
        Assert.Equal(50, (await baskets.FreeAsync(t.First, Day, 0, default))[t.Chair]);
        await t.ConfirmAsync(Manager, 1);
        Assert.Equal(0, (await baskets.FreeAsync(t.First, Day, 0, default))[t.Chair]);
        Assert.Equal(50, (await baskets.FreeAsync(t.First, Day.AddDays(1), 0, default))[t.Chair]);
        Assert.Contains("fully booked", await baskets.DayProblemAsync(t.First, Day, 0, default));
        Assert.Equal(RoomResult.Ok, await t.Studio.EndAsync(t.Request, Manager, "We moved abroad.", default));
        Assert.Equal(50, (await baskets.FreeAsync(t.First, Day, 0, default))[t.Chair]);
    }

    [Fact]
    public async Task ExpiredPricesTheMinimumOrderAndFixedPartsAreChecked()
    {
        using var t = await Table.LaidAsync();
        await t.SendAsync(Organiser, 0, t.Basket(chairs: 10));
        t.Db.EventSettings.Add(new EventSettings { PartnerId = t.First, MinimumOrder = 55 });
        await t.Db.SaveChangesAsync();
        t.Clear();
        Assert.Contains("from 55", (await t.SendAsync(Manager, 1, t.Basket(chairs: 2))).Message);
        Assert.Contains("always included", (await t.SendAsync(Manager, 1, [new("feature", t.Chair, 40, null)])).Message);
        await t.Db.EventProposals.ExecuteUpdateAsync(set => set.SetProperty(row => row.ValidUntil, DateTime.UtcNow.AddMinutes(-1)));
        t.Clear();
        Assert.Contains("run out", (await t.ConfirmAsync(Manager, 1)).Message);
        Assert.Equal(RoomResult.Ok, await t.SendAsync(Manager, 1, t.Basket(chairs: 10)));                 // asking for new prices is allowed without a change
    }

    [Theory]
    [InlineData(Manager, RequestStatus.Withdrawn)]
    [InlineData(Organiser, RequestStatus.Cancelled)]
    public async Task CancellingAConfirmedEventNeedsAReasonAndTellsTheGuests(int who, string status)
    {
        using var t = await Table.LaidAsync();
        await t.SendAsync(Organiser, 0, t.Basket(chairs: 10));
        await t.ConfirmAsync(Manager, 1);
        Assert.Equal(RoomOutcome.Invalid, (await t.Studio.EndAsync(t.Request, who, " ", default)).Outcome);
        t.Clear();
        Assert.Equal(RoomResult.Ok, await t.Studio.EndAsync(t.Request, who, "A family matter.", default));
        Assert.Equal(status, await t.Db.PartnerRequests.Select(row => row.Status).SingleAsync());
        Assert.True(await t.Db.Notifications.AnyAsync(row => row.UserId == Rival && row.Title == "The event was cancelled" && row.Detail == "Test event"));
        Assert.Equal("A family matter.", await t.Db.RequestEvents.OrderByDescending(row => row.Id).Select(row => row.Reason).FirstAsync());
    }

    [Fact]
    public async Task GuestsComeOnlyAfterTheConfirmationAndNeverSeeThePrice()
    {
        using var t = await Table.LaidAsync();
        await t.Db.RoomMembers.Where(row => row.UserId != Manager).ExecuteDeleteAsync();
        t.Clear();
        var friend = await SecondPerson.AddUserAsync(t.Db);
        var code = await t.Db.Rooms.Select(row => row.JoinCode).SingleAsync();
        Assert.NotEqual(RoomOutcome.Ok, (await t.Scenario.Membership.JoinAsync(code, friend)).Outcome);
        t.Clear();
        await t.SendAsync(Organiser, 0, t.Basket(chairs: 10));
        await t.ConfirmAsync(Manager, 1);
        // Another organiser runs a business, so that account is never a guest.
        Assert.Equal(RoomOutcome.Forbidden, (await t.Scenario.Membership.JoinAsync(code, Rival)).Outcome);
        t.Clear();
        Assert.Equal(RoomOutcome.Ok, (await t.Scenario.Membership.JoinAsync(code, friend)).Outcome);
        t.Clear();
        var guest = await t.SeenByAsync(friend);
        Assert.Null(guest.EventPlan!.Total);
        Assert.Empty(guest.EventPlan.Lines);
        Assert.Equal("", guest.EventPlan.Organizer);
        Assert.Null(guest.EventPlan.RequestId);
        Assert.Equal("", guest.Note);
        Assert.Equal(60m, (await t.SeenByAsync(Manager)).EventPlan!.Total);
        await t.Db.RoomMembers.Where(row => row.UserId == friend).ExecuteUpdateAsync(set => set.SetProperty(row => row.Status, "declined"));
        Assert.Equal(new EventRsvpCountsDto(0, 1, 0), (await t.SeenByAsync(Manager)).RsvpCounts);     // refusing the invitation counts as “can’t go”
        await t.Db.RoomMembers.Where(row => row.UserId == friend).ExecuteUpdateAsync(set => set.SetProperty(row => row.Status, "joined"));

        using var http = new HttpClient();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var brief = await new PlanBriefService(t.Db, t.Scenario.Rooms, new AiTextClient(new AiChatClient(http), Options.Create(new AiOptions())), Links, cache).BriefAsync(t.Room, friend);
        Assert.DoesNotContain("JD", brief!.Share + string.Join(" ", brief.Lines));
        Assert.Contains("at 6:30 PM", brief.Share);
    }

    [Theory]
    [InlineData("""[{"kind":"feature","id":1,"quantity":0}]""")]
    [InlineData("""[{"kind":"feature","id":1,"quantity":1},{"kind":"feature","id":1,"quantity":2}]""")]
    [InlineData("""[{"kind":"secret","id":1,"quantity":1}]""")]
    [InlineData("""[null]""")]
    [InlineData("""{"id":1}""")]
    [InlineData("nonsense")]
    [InlineData(null)]
    public void ABrokenBasketIsRefused(string? json) => Assert.Null(StudioBasket.Read(json));

    [Fact]
    public void ComparingShowsEachKindOfChange()
    {
        static OfferItem Line(int id, short quantity, decimal price = 5, string? note = null) => new() { Kind = "feature", SourceId = id, Label = "Item " + id, Quantity = quantity, UnitPrice = price, Unit = "per_item", Note = note };
        var changes = StudioBasket.Compare([Line(1, 1), Line(2, 5), Line(3, 5), Line(4, 1), Line(5, 1)], [Line(2, 6), Line(3, 4), Line(4, 1, 7), Line(5, 1, note: "White"), Line(6, 1)]);
        Assert.Equal([(2, BasketChange.More), (3, BasketChange.Fewer), (4, BasketChange.Price), (5, BasketChange.Note), (6, BasketChange.Added), (1, BasketChange.Removed)], changes.Select(row => (row.SourceId, row.Change)));
    }

    /// <summary>One event for ten guests with 500 JD, two organisers, and the first one's catalogue: chairs, tea and delivery.</summary>
    private sealed class Table : IDisposable
    {
        public PlanningScenario Scenario { get; } = new();
        public Data.GatherDbContext Db => Scenario.Db;
        public StudioService Studio => new(Db, new StudioBasket(Db), new StudioSignal());
        public EventBriefService Briefs => new(Db, new StudioBasket(Db), new StudioSignal());
        public int Room, First, Second, Request, Chair, Tea, Delivery;
        private int _city;

        public static async Task<Table> LaidAsync(bool open = true)
        {
            var t = new Table();
            var city = new City { Name = "Amman", Region = "central" };
            t.Db.Cities.Add(city);
            await t.Db.SaveChangesAsync();
            (t.Room, t._city) = (t.Scenario.Room.Id, city.Id);
            await t.Db.Rooms.ExecuteUpdateAsync(set => set.SetProperty(row => row.Name, "Test event").SetProperty(row => row.GatherType, "other").SetProperty(row => row.Stage, "setup").SetProperty(row => row.CityId, city.Id)
                .SetProperty(row => row.StartDate, Day).SetProperty(row => row.EndDate, Day).SetProperty(row => row.EventTime, new TimeOnly(18, 30)).SetProperty(row => row.Note, "For organisers only")
                .SetProperty(row => row.EventBudget, 500m).SetProperty(row => row.GuestCount, (short)10));
            t.First = await t.PartnerAsync(Organiser);
            t.Second = await t.PartnerAsync(Rival);
            var chair = new EventFeature { PartnerId = t.First, Name = "Chair", Category = "furniture", Price = 2, Unit = "per_item", Available = 50 };
            var tea = new EventFeature { PartnerId = t.First, Name = "Tea", Category = "catering", Price = 3, Unit = "per_guest" };
            var delivery = new EventFeature { PartnerId = t.First, Name = "Delivery", Category = "delivery", Price = 40, Unit = "per_event", AlwaysIncluded = true };
            t.Db.EventFeatures.AddRange(chair, tea, delivery);
            await t.Db.SaveChangesAsync();
            (t.Chair, t.Tea, t.Delivery) = (chair.Id, tea.Id, delivery.Id);
            t.Clear();
            if (!open) return t;
            Assert.Equal(RoomResult.Ok, (await t.Briefs.SendAsync(t.Room, Manager, [t.First], default)).Result);
            t.Request = await t.Db.PartnerRequests.Select(row => row.Id).SingleAsync();
            t.Clear();
            Assert.Equal(RoomResult.Ok, await t.Briefs.AcceptAsync(t.Request, Organiser, default));
            t.Clear();
            Assert.Equal(RoomResult.Ok, await t.Studio.OpenAsync(t.Request, Manager, default));
            t.Clear();
            return t;
        }

        public async Task<int> PartnerAsync(int owner)
        {
            var today = PartnerVisibility.AmmanToday();
            var partner = new Partner
            {
                OwnerId = owner, PartnerType = "events", IsPublished = true, Name = "Organiser " + owner, CityId = _city, Application = new PartnerApplication { UserId = owner, Status = "approved", PartnerType = "events" }
            };
            partner.PartnerSubscriptions.Add(new PartnerSubscription { Status = "active", PlanCode = "trial", StartsOn = today.AddDays(-5), EndsOn = today });
            Db.Partners.Add(partner);
            await Db.SaveChangesAsync();
            Clear();
            return partner.Id;
        }

        public List<BasketLine> Basket(int chairs, int tea = 0)
        {
            List<BasketLine> lines = [new("feature", Chair, chairs, null), new("feature", Delivery, 1, null)];
            if (tea > 0) lines.Add(new("feature", Tea, tea, null));
            return lines;
        }

        public async Task<RoomResult> SendAsync(int user, int version, IReadOnlyList<BasketLine> lines) { Clear(); var result = await Studio.SendAsync(Request, user, version, lines, null, default); Clear(); return result; }
        public async Task<RoomResult> ConfirmAsync(int user, int version, decimal? extra = null) { Clear(); var result = await Studio.ConfirmAsync(Request, user, version, extra, default); Clear(); return result; }
        public Task<EventProposal> ProposalAsync(int version) => Db.EventProposals.AsNoTracking().SingleAsync(row => row.RequestId == Request && row.Version == version);
        public Task<EventStudio> StudioRowAsync() => Db.EventStudios.AsNoTracking().SingleAsync(row => row.RequestId == Request);
        public Task<string> StageAsync() => Db.Rooms.Where(row => row.Id == Room).Select(row => row.Stage).SingleAsync();
        public async Task<RoomDto> SeenByAsync(int user) => (await Scenario.Rooms.GetForUserAsync(user, "Someone")).Rooms.OfType<RoomDto>().Single(row => row.Id == Room.ToString());
        public void Clear() => Db.ChangeTracker.Clear();
        public void Dispose() => Scenario.Dispose();
    }
}
