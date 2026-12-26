using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Partners;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>A page reads only the partners it shows, and a hidden one is never among them.</summary>
public class DirectoryTests
{
    [Fact]
    public async Task OnlyTheAskedPublicPartnersAreRead()
    {
        using var s = new PlanningScenario();
        var (open, hidden) = (await PartnerAsync(s, Member, true), await PartnerAsync(s, Third, false));
        var catalog = new ProviderCatalog(new ProviderQueryService(s.Db));
        string[] ids = ["partner-" + open, "partner-" + hidden, "partner-999", "partner--1", "partner-x", "place-7", "nonsense", ""];
        Assert.Equal("Partner " + Member, (await catalog.FindAsync(ids[0], ids, default))?.Name);
        foreach (var id in ids.Skip(1)) Assert.Null(await catalog.FindAsync(id, default));
        Assert.Equal(["partner-" + open], (await new ProviderQueryService(s.Db).GetAsync(ids, default)).Select(row => row.Id));
    }

    [Fact]
    public async Task TheSmallCardSaysTheSameAsTheFullDetails()
    {
        using var s = new PlanningScenario();
        var id = await PartnerAsync(s, Member, true);
        await PartnerAsync(s, Third, false);
        s.Db.GalleryPhotos.AddRange(new GalleryPhoto { PartnerId = id, Url = "/assets/img/providers/a.jpg", SortOrder = 1 }, new GalleryPhoto { PartnerId = id, Url = "/assets/img/providers/b.jpg", SortOrder = 2, IsCover = true });
        var menu = new MenuCategory { PartnerId = id, Name = "Mains" };
        s.Db.MenuCategories.Add(menu);
        await s.Db.SaveChangesAsync();
        foreach (var (price, moderation) in new[] { (8m, "visible"), (12.5m, "visible"), (90m, "hidden") })
            s.Db.MenuItems.Add(new MenuItem { PartnerId = id, CategoryId = menu.Id, Name = "Dish " + price, Price = price, Listing = new Listing { PartnerId = id, Kind = "menu_item", Moderation = moderation, HiddenReason = moderation == "hidden" ? "Wrong price" : null } });
        await s.Db.SaveChangesAsync();
        var directory = new ProviderQueryService(s.Db);
        var card = Assert.Single(await directory.CardsAsync(default), row => row.Type == "restaurant");        // the scenario also has places
        var full = Assert.Single(await directory.GetAsync([card.Id], default));
        Assert.Equal("8–12.5 JD pp", card.Price);
        Assert.Equal("/assets/img/providers/b.jpg", card.Photo);
        Assert.Equal((full.Name, full.City, full.Area, full.Category, full.PlanType, full.Workspace.Profile.Price), (card.Name, card.City, card.Area, card.Category, card.PlanType, card.Price));
    }

    private static async Task<int> PartnerAsync(PlanningScenario s, int owner, bool published)
    {
        var today = PartnerVisibility.AmmanToday();
        var partner = new Partner
        {
            OwnerId = owner, PartnerType = "restaurant", IsPublished = published, Name = "Partner " + owner, Category = "Levantine", Area = "Weibdeh",
            City = await s.Db.Cities.FindAsync(1) ?? new City { Name = "Amman", Region = "central" },
            Application = new PartnerApplication { UserId = owner, Status = "approved", PartnerType = "restaurant" }
        };
        s.Db.Partners.Add(partner);
        await s.Db.SaveChangesAsync();
        s.Db.PartnerSubscriptions.Add(new PartnerSubscription { PartnerId = partner.Id, Status = "active", PlanCode = "trial", StartsOn = today, EndsOn = today.AddDays(30) });
        await s.Db.SaveChangesAsync();
        return partner.Id;
    }
}
