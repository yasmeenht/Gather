using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Insights shows only what was counted: no other partner, no single group's choice, no percentage from a handful of rows.</summary>
public class InsightsTests
{
    private static readonly DateOnly Today = PartnerVisibility.AmmanToday();
    private static readonly DateTime Now = DateTime.UtcNow;

    [Fact]
    public async Task ANewPartnerSeesAnEmptyPageAndNoPercentage()
    {
        using var s = new PlanningScenario();
        var page = await BuildAsync(s, await PartnerAsync(s, Member));
        Assert.True(page.IsEmpty);
        Assert.Empty(page.Figures);
        Assert.Null(page.Views.Since);
        Assert.False(page.Times.Enough);
    }

    [Fact]
    public async Task OnlyTheOwnRequestsOfThePeriodAreCounted()
    {
        using var s = new PlanningScenario();
        var mine = await PartnerAsync(s, Member);
        var other = await PartnerAsync(s, Third);
        await RequestAsync(s, mine, RequestStatus.Confirmed, daysAgo: 2);
        await RequestAsync(s, mine, RequestStatus.Declined, daysAgo: 40);
        await RequestAsync(s, other, RequestStatus.Confirmed, daysAgo: 2);

        var weeks = await BuildAsync(s, mine);
        Assert.Equal((1, 1), (weeks.Requests, weeks.Trend.Sum(row => row.Total)));
        Assert.Equal(["Confirmed"], weeks.Outcomes.Select(row => row.Name));
        Assert.Equal("1 of 1", weeks.Figures.Single(row => row.Label == "confirmed").Value);        // no "100%" from one request
        var quarter = await BuildAsync(s, mine, "quarter");
        Assert.Equal((2, 2), (quarter.Requests, quarter.Trend.Sum(row => row.Total)));
        Assert.Equal(13, quarter.Trend.Count);
    }

    [Fact]
    public async Task TheStepsStayHiddenUntilFiveGroupsSawThePartner()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s, Member);
        for (var i = 0; i < InsightMath.Enough - 1; i++) await SuggestAsync(s, partner, chosen: i == 0);
        var few = await BuildAsync(s, partner);
        Assert.Equal(4, few.Path.Suggested);
        Assert.Empty(few.Path.Steps);

        var room = await SuggestAsync(s, partner, chosen: true);
        await RequestAsync(s, partner, RequestStatus.Confirmed, daysAgo: 0, room);
        await RequestAsync(s, partner, RequestStatus.Confirmed, daysAgo: 0);         // a group from before this time is not a step of these five
        Assert.Equal([5m, 2m, 1m, 1m], (await BuildAsync(s, partner)).Path.Steps.Select(row => row.Value));
    }

    [Fact]
    public async Task DaysBeforeCountingStartedAreUnknownNotZero()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s, Member);
        s.Db.PartnerDailyStats.AddRange(new PartnerDailyStat { PartnerId = partner.Id, StatDate = Today.AddDays(-3), ProfileViews = 4, ListingOpens = 1 },
            new PartnerDailyStat { PartnerId = partner.Id, StatDate = Today, ProfileViews = 2 });
        await s.Db.SaveChangesAsync();
        var views = (await BuildAsync(s, partner)).Views;
        Assert.Equal((Today.AddDays(-3), 6, 1, 4), (views.Since, views.Total, views.FromPlans, views.Known));
        Assert.Equal(28, views.Buckets.Count);
    }

    [Fact]
    public async Task AMissedRequestBecomesAnIdeaThatNamesItsNumber()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s, Member);
        await RequestAsync(s, partner, RequestStatus.Expired, daysAgo: 3);
        var tips = (await BuildAsync(s, partner)).Tips;
        Assert.Contains(tips, tip => tip.Title == "1 request ended without your answer");
        Assert.True(tips.Count <= 3);
    }

    [Theory]
    [InlineData("activity")]
    [InlineData("guide")]
    [InlineData("events")]
    public async Task EveryKindOfPartnerHasAPage(string type)
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s, Member, type);
        await RequestAsync(s, partner, RequestStatus.Confirmed, daysAgo: 1);
        var page = await BuildAsync(s, partner, "year");
        Assert.Equal((1, 12), (page.Requests, page.Trend.Count));
        Assert.NotEmpty(page.Blocks);
        Assert.DoesNotContain(page.Figures, row => row.Label.Contains("price"));         // an average needs three events
    }

    [Fact]
    public void AComparisonNeedsEnoughBeforeAndAPartnerWhoWasThere()
    {
        Assert.Equal(20, InsightMath.Change(12, 10, true));
        Assert.Null(InsightMath.Change(12, 4, true));
        Assert.Null(InsightMath.Change(12, 10, false));
        Assert.Equal(("3 of 4", "60%"), (InsightMath.Share(3, 4), InsightMath.Share(3, 5)));
    }

    [Theory]
    [InlineData("weeks", 28)]
    [InlineData("quarter", 91)]
    [InlineData("anything else", 28)]
    public void ThePeriodsBeforeAndAfterAreEquallyLong(string key, int days)
    {
        var period = InsightMath.Period(key, Today);
        Assert.Equal(days, period.To.DayNumber - period.From.DayNumber + 1);
        Assert.Equal(days, period.From.DayNumber - period.PreviousFrom.DayNumber);
    }

    [Fact]
    public void AYearHasTwelveMonthsAndCoversEachDayOnce()
    {
        var period = InsightMath.Period("year", new(2028, 2, 29));
        var months = InsightMath.Buckets(period, (from, to) => (to.DayNumber - from.DayNumber + 1, 0));
        Assert.Equal((12, new DateOnly(2027, 3, 1), new DateOnly(2028, 2, 29)), (months.Count, months[0].From, months[^1].To));
        Assert.Equal(period.To.DayNumber - period.From.DayNumber + 1, months.Sum(row => row.Total));
    }

    [Fact]
    public void TheAnswerTimeIsTheMiddleOneAndIgnoresImportedRequests()
    {
        Assert.Equal(TimeSpan.FromHours(3), InsightMath.Median([TimeSpan.FromHours(90), TimeSpan.FromHours(2), TimeSpan.FromHours(3)]));
        Assert.Null(InsightMath.Median([]));
        InsightRequest Request(params InsightStep[] steps) => new(1, 1, RequestStatus.Confirmed, Today, null, 4, Now, steps);
        var answer = new InsightStep("status", RequestStatus.Confirmed, "partner", Now.AddHours(2));
        Assert.Equal(TimeSpan.FromHours(2), Request(new("created", RequestStatus.New, "group", Now), answer).AnsweredAfter);
        Assert.Null(Request(new("imported", RequestStatus.New, "system", Now), answer).AnsweredAfter);
        Assert.Null(Request(new InsightStep("status", RequestStatus.Withdrawn, "group", Now)).AnsweredAfter);
    }

    [Fact]
    public void ANightVisitBelongsToTheEveningBefore()
    {
        var friday = new DateOnly(2026, 12, 25);
        InsightRequest At(DateOnly date, TimeOnly? time) => new(1, 1, RequestStatus.New, date, time, 4, Now, []);
        var times = InsightMath.Times([At(friday, new(19, 0)), At(friday.AddDays(1), new(1, 30)), At(friday, null)]);
        Assert.Equal((2, 1, 1), (times.Counted, times.Cells[2][5], times.Cells[3][5]));
    }

    private static Task<InsightsViewModel> BuildAsync(PlanningScenario s, Partner partner, string? period = null)
    {
        s.Db.ChangeTracker.Clear();
        return new InsightsService(s.Db).BuildAsync(partner, period, default);
    }

    private static async Task<Partner> PartnerAsync(PlanningScenario s, int owner, string type = "restaurant")
    {
        var partner = new Partner
        {
            OwnerId = owner, PartnerType = type, IsPublished = true, Name = "Partner " + owner, GatherSeats = 20, TotalSeats = 20,
            Application = new PartnerApplication { UserId = owner, Status = "approved", PartnerType = type }
        };
        s.Db.Partners.Add(partner);
        await s.Db.SaveChangesAsync();
        return partner;
    }

    private static async Task<int> RoomAsync(PlanningScenario s)
    {
        var room = new Room { Name = "Group", JoinCode = Guid.NewGuid().ToString("N")[..8], GatherType = "restaurant", CreatedBy = Manager, StartDate = Day, EndDate = Day };
        s.Db.Rooms.Add(room);
        await s.Db.SaveChangesAsync();
        return room.Id;
    }

    private static async Task<int> SuggestAsync(PlanningScenario s, Partner partner, bool chosen)
    {
        var room = await RoomAsync(s);
        s.Db.Recommendations.Add(new Recommendation
        {
            RoomId = room, PartnerId = partner.Id, Rank = 1, Title = partner.Name, MatchScore = 80, IsFinal = chosen,
            PlannedDate = chosen ? Day : null, PlannedTime = chosen ? new TimeOnly(19, 0) : null, LockedBy = chosen ? Manager : null, LockedAt = chosen ? Now : null
        });
        await s.Db.SaveChangesAsync();
        return room;
    }

    private static async Task RequestAsync(PlanningScenario s, Partner partner, string status, int daysAgo, int? room = null)
    {
        var row = new PartnerRequest
        {
            RoomId = room ?? await RoomAsync(s), PartnerId = partner.Id, RequestedBy = Manager, RequestedDate = Day, RequestedTime = new(19, 0), GroupSize = 4, TotalBudget = 100,
            CreatedAt = Now.AddDays(-daysAgo)
        }.Created(Manager);
        if (status != RequestStatus.New) row.MoveTo(status, null, status == RequestStatus.Expired ? "system" : "partner", row.CreatedAt.AddHours(1));
        s.Db.PartnerRequests.Add(row);
        await s.Db.SaveChangesAsync();
    }
}
