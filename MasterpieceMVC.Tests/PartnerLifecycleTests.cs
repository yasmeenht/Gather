using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class PartnerLifecycleTests
{
    private static readonly DateOnly Today = PartnerVisibility.AmmanToday();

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
}
