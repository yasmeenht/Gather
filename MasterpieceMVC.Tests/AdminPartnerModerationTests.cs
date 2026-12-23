using System.Text.Json;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Admin;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class AdminPartnerModerationTests
{
    [Fact]
    public async Task AdministratorsCanSuspendAndRestoreWithoutAutomaticallyRepublishing()
    {
        using var scenario = new PlanningScenario();
        await AdministratorSettingsTests.MakeAdminAsync(scenario, Manager);
        var partner = new Partner { OwnerId = Member, Name = "Workshop", PartnerType = "activity",
            Status = "active", IsPublished = true };
        scenario.Db.Partners.Add(partner);
        await scenario.Db.SaveChangesAsync();
        var service = new AdminPartnerModeration(scenario.Db);
        var suspend = new AdminStatusInput("suspended", "Rules violation");

        Assert.Null(await service.ListAsync(Member, null, 1, 25, default));
        Assert.Equal(403, (await service.SetStatusAsync(Member, partner.Id, suspend, default)).StatusCode);
        Assert.Equal(400, (await service.SetStatusAsync(Manager, partner.Id, suspend with { Reason = " " }, default)).StatusCode);
        Assert.Equal(204, (await service.SetStatusAsync(Manager, partner.Id, suspend, default)).StatusCode);
        Assert.Equal(204, (await service.SetStatusAsync(Manager, partner.Id, suspend, default)).StatusCode);

        var row = Assert.Single((await service.ListAsync(Manager, "Workshop", 1, 25, default))!.Rows);
        Assert.Equal("suspended", row.Status);
        Assert.Equal(suspend.Reason, row.Reason);
        Assert.False(row.Published);
        Assert.Equal(1, await scenario.Db.Notifications.CountAsync(n => n.PartnerId == partner.Id));

        Assert.Equal(204, (await service.SetStatusAsync(Manager, partner.Id, new("active", "Review completed"), default)).StatusCode);
        await scenario.Db.Entry(partner).ReloadAsync();
        Assert.Equal("active", partner.Status);
        Assert.Null(partner.SuspensionReason);
        Assert.False(partner.IsPublished);
        Assert.Equal(2, await scenario.Db.Notifications.CountAsync(n => n.PartnerId == partner.Id));
    }

    [Fact]
    public async Task DirectListingModerationRequiresAdminAndCorrectPartner()
    {
        using var scenario = new PlanningScenario();
        await AdministratorSettingsTests.MakeAdminAsync(scenario, Manager);
        var partner = new Partner { OwnerId = Member, Name = "Restaurant", PartnerType = "restaurant", Status = "active" };
        var listing = new Listing { Partner = partner, Kind = "menu_item", Moderation = "visible" };
        scenario.Db.Listings.Add(listing);
        await scenario.Db.SaveChangesAsync();
        var service = new AdminPartnerModeration(scenario.Db);

        Assert.Null(await service.ListingsAsync(Member, partner.Id, 1, 25, default));
        Assert.Equal(403, (await service.HideListingAsync(Member, partner.Id, listing.Id, "Misleading information", default)).StatusCode);
        Assert.Equal(404, (await service.HideListingAsync(Manager, partner.Id + 1, listing.Id, "Misleading information", default)).StatusCode);
        Assert.Equal(204, (await service.HideListingAsync(Manager, partner.Id, listing.Id, "Misleading information", default)).StatusCode);
        Assert.Equal(204, (await service.HideListingAsync(Manager, partner.Id, listing.Id, "Another reason", default)).StatusCode);
        listing.ReviewRequestedAt = DateTime.UtcNow;
        await scenario.Db.SaveChangesAsync();
        var row = Assert.Single((await service.ListingsAsync(Manager, partner.Id, 1, 25, default))!.Rows);
        Assert.Equal("hidden", row.Moderation);
        Assert.Equal("Misleading information", row.Reason);
        Assert.Equal(Manager, listing.ModeratedBy);
        Assert.True(row.CanRestore);
        Assert.NotNull(row.ReviewRequestedAt);
        Assert.Equal(1, await scenario.Db.Notifications.CountAsync(n => n.PartnerId == partner.Id));
        Assert.Equal(403, (await service.RestoreListingAsync(Member, partner.Id, listing.Id, "Reviewed", default)).StatusCode);
        Assert.Equal(204, (await service.RestoreListingAsync(Manager, partner.Id, listing.Id, "Reviewed", default)).StatusCode);
        Assert.Equal(204, (await service.RestoreListingAsync(Manager, partner.Id, listing.Id, "Repeated", default)).StatusCode);
        Assert.Equal("visible", listing.Moderation);
        Assert.Null(listing.ReviewRequestedAt);
        Assert.Equal(2, await scenario.Db.Notifications.CountAsync(n => n.PartnerId == partner.Id));
        listing.Moderation = "hidden";
        listing.HiddenReason = "Hidden by the owner";
        await scenario.Db.SaveChangesAsync();
        Assert.Equal(409, (await service.RestoreListingAsync(Manager, partner.Id, listing.Id, "Reviewed", default)).StatusCode);
    }

    [Fact]
    public void ProviderFixtureIsCopiedOutsideThePublicWebRoot()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "Seeding", "Fixtures", "providers.json");
        using var fixture = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(40, fixture.RootElement.GetProperty("providers").GetArrayLength());
    }
}
