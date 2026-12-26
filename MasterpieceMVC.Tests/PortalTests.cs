using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Tests;

/// <summary>The sidebar and the Overview of the partner portal.</summary>
public class PortalTests
{
    [Theory]
    [InlineData("restaurant", "Menu & offers")]
    [InlineData("activity", "Activities")]
    [InlineData("guide", "Tours")]
    [InlineData("events", "Services")]
    public void EveryKindOfPartnerHasItsOwnListingsButTheSameOrder(string type, string listings)
    {
        var sections = PortalService.Sections(type);
        Assert.Equal(["Overview", "Requests", "Calendar", listings, "Insights", "Business"], sections.Select(section => section.Label));
        Assert.Equal(type == "activity", sections.Any(section => section.Has("Sessions")));
        Assert.Equal(type != "events", sections.Any(section => section.Has("Gallery")));
    }

    [Fact]
    public async Task TheOverviewCountsOnlyThisPartnersRealRequests()
    {
        using var s = new PlanningScenario();
        var mine = await PartnerAsync(s);
        var other = await PartnerAsync(s);
        var today = PartnerVisibility.AmmanToday();
        await AddAsync(s, mine, RequestStatus.Confirmed, today.AddDays(2), 6);
        await AddAsync(s, mine, RequestStatus.Confirmed, today.AddDays(-3), 20);
        await AddAsync(s, mine, RequestStatus.New, today.AddDays(4), 4);
        await AddAsync(s, other, RequestStatus.Confirmed, today.AddDays(1), 9);

        var overview = await new PortalService(s.Db, new SubscriptionService(s.Db)).OverviewAsync(mine, "Rana Saleh", default);

        var next = Assert.Single(overview.Bookings);
        Assert.Equal((6, "In 2 days"), (next.People, next.Countdown(today)));
        Assert.Equal(6, overview.Days.Sum(day => day.People));
        Assert.Equal(["1", "1"], overview.Figures.Take(2).Select(figure => figure.Value));
        // Two bookings are too few for "a usual group".
        Assert.DoesNotContain(overview.Figures, figure => figure.Label.Contains("usual"));
        Assert.Contains(overview.Tasks, task => task.Urgent && task.Link.StartsWith("/Workspace/Conversation/"));
    }

    [Fact]
    public async Task ReadinessLinksToWhatIsMissing()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s);
        partner.Description = "Too short";
        await s.Db.SaveChangesAsync();
        var overview = await new PortalService(s.Db, new SubscriptionService(s.Db)).OverviewAsync(partner, "Rana", default);
        Assert.Contains(overview.Ready, item => !item.Done && item.Action == "Profile");
        Assert.InRange(overview.ReadyPercent, 0, 99);
    }

    [Fact]
    public async Task ASuspendedPartnerIsOnlyToldThatItIsSuspended()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s);
        (partner.Status, partner.IsPublished, partner.SuspensionReason) = ("suspended", false, "Permit expired.");
        await s.Db.SaveChangesAsync();
        var overview = await new PortalService(s.Db, new SubscriptionService(s.Db)).OverviewAsync(partner, "Rana", default);
        Assert.Equal("Permit expired.", Assert.Single(overview.Tasks).Text);
    }

    [Fact]
    public async Task NobodyGetsTheSidebarOfAnotherOwnersBusiness()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s);
        var portal = new PortalService(s.Db, new SubscriptionService(s.Db));
        Assert.Equal(partner.Name, (await portal.NavAsync(partner.OwnerId, partner.Id, default))!.Name);
        Assert.Null(await portal.NavAsync(PlanningScenario.Third, partner.Id, default));
    }

    [Fact]
    public void APartThatWasNotLoadedFailsLoudly()
    {
        var get = typeof(WorkspaceViewModel).GetProperty("Gallery")!;
        var empty = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(WorkspaceViewModel));
        Assert.IsType<InvalidOperationException>(Assert.Throws<System.Reflection.TargetInvocationException>(() => get.GetValue(empty)).InnerException);
    }

    private static async Task<Partner> PartnerAsync(PlanningScenario s)
    {
        var partner = new Partner
        {
            OwnerId = PlanningScenario.Member, PartnerType = "restaurant", IsPublished = true, Name = "Sufra",
            Application = new PartnerApplication { UserId = PlanningScenario.Member, Status = "approved", PartnerType = "restaurant" }
        };
        s.Db.Partners.Add(partner);
        if (!await s.Db.SiteSettings.AnyAsync()) s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1 });
        await s.Db.SaveChangesAsync();
        return partner;
    }

    private static async Task AddAsync(PlanningScenario s, Partner partner, string status, DateOnly date, short people)
    {
        s.Db.PartnerRequests.Add(new PartnerRequest { RoomId = s.Room.Id, PartnerId = partner.Id, RequestedBy = PlanningScenario.Manager, Intent = "reservation",
            Status = status, RequestedDate = date, GroupSize = people, TotalBudget = 100 });
        await s.Db.SaveChangesAsync();
    }
}
