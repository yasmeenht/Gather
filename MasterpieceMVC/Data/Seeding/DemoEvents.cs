using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Events;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data.Seeding;

/// <summary>The invented catalogues of the example event organisers. An organiser who already has items keeps what is there.</summary>
public static partial class DemoProviderImporter
{
    private sealed record DemoItem(string Name, decimal Price, string Unit, string Category, string? Description, int? Available, bool AlwaysIncluded);
    private sealed record DemoOrganiser(string Organiser, string[] Cities, short MaxGuests, EventRulesInput Rules, EventPackageInput Package, DemoItem[] Items);

    private static async Task<int> ImportCataloguesAsync(GatherDbContext db, string contentRootPath)
    {
        var text = await File.ReadAllTextAsync(Path.Combine(contentRootPath, "Data", "Seeding", "Fixtures", "events.json"));
        var cities = await db.Cities.AsNoTracking().ToDictionaryAsync(row => row.Name, row => row.Id);
        var added = 0;
        foreach (var demo in JsonSerializer.Deserialize<List<DemoOrganiser>>(text, JsonSerializerOptions.Web)!)
        {
            var partner = await db.Partners.SingleOrDefaultAsync(row => row.PartnerType == "events" && row.Owner.Email == demo.Organiser);
            if (partner is null || await db.EventFeatures.AnyAsync(row => row.PartnerId == partner.Id)) continue;
            foreach (var item in demo.Items)
            {
                if (!EventCatalog.IsUnit(item.Unit) || EventCatalog.Category(item.Category).Id != item.Category) throw new ValidationException($"The example item \"{item.Name}\" is not valid.");
                db.EventFeatures.Add(new EventFeature
                {
                    PartnerId = partner.Id, Name = item.Name, Price = item.Price, Unit = item.Unit, Category = item.Category, Description = item.Description,
                    Available = item.Available, AlwaysIncluded = item.AlwaysIncluded
                });
            }
            added += demo.Items.Length;
            if (!await db.EventPackages.AnyAsync(row => row.PartnerId == partner.Id))
                db.EventPackages.Add(new EventPackage { PartnerId = partner.Id, Title = demo.Package.Title, Included = demo.Package.Included, Price = demo.Package.Price });
            if (!await db.EventSettings.AnyAsync(row => row.PartnerId == partner.Id))
            {
                db.EventSettings.Add(new EventSettings
                {
                    PartnerId = partner.Id, EventsPerDay = demo.Rules.EventsPerDay, OfferDays = demo.Rules.OfferDays,
                    MinimumOrder = demo.Rules.MinimumOrder, CancellationPolicy = demo.Rules.CancellationPolicy
                });
                partner.MaxGroup = demo.MaxGuests;
            }
            partner.ServiceCityIdsJson ??= JsonSerializer.Serialize(demo.Cities.Where(cities.ContainsKey).Select(name => cities[name]).Order());
            await db.SaveChangesAsync();
        }
        return added;
    }
}
