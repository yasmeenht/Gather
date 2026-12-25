using System.Text.Json;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Tours;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data.Seeding;

/// <summary>The invented tours of the example guides. A guide who already has a tour keeps what is there.</summary>
public static partial class DemoProviderImporter
{
    private sealed record DemoTour(string Guide, string?[][] Route, TimeOnly? WeeklyAt);

    private static async Task<int> ImportToursAsync(GatherDbContext db, string contentRootPath)
    {
        var rows = JsonSerializer.Deserialize<List<JsonElement>>(await File.ReadAllTextAsync(Path.Combine(contentRootPath, "Data", "Seeding", "Fixtures", "tours.json")))!;
        var tours = rows.Select(row => (Demo: row.Deserialize<DemoTour>()!, Input: row.Deserialize<TourInput>()!)).ToList();
        var places = await db.Places.AsNoTracking().Where(row => row.Kind == "destination" && row.Status == "live").Select(row => new { row.Id, row.Name }).ToListAsync();
        var service = new TourService(db);
        var added = 0;
        foreach (var group in tours.GroupBy(tour => tour.Demo.Guide))
        {
            var guide = await db.Partners.SingleOrDefaultAsync(row => row.PartnerType == "guide" && row.Owner.Email == group.Key);
            if (guide is null) continue;
            if (!await db.TourPackages.AnyAsync(row => row.PartnerId == guide.Id))
                foreach (var (demo, input) in group)
                {
                    var route = demo.Route.Select(stop => (Place: places.FirstOrDefault(place => place.Name.StartsWith(stop[0]!, StringComparison.OrdinalIgnoreCase)), Note: stop[1])).ToList();
                    // Someone removed one of the places: the example would tell a wrong story without it.
                    if (route.Any(stop => stop.Place is null)) continue;
                    (input.Stops, input.Notes, input.FixedDates) = ([.. route.Select(stop => stop.Place!.Id)], [.. route.Select(stop => stop.Note)], demo.WeeklyAt is not null);
                    if ((await service.SaveAsync(guide, null, input, null, _ => { }, default)).Outcome != RoomOutcome.Ok)
                        throw new InvalidOperationException($"The example tour \"{input.Name}\" is not valid.");
                    await db.SaveChangesAsync();
                    added++;
                }

            // Fixed dates pass, so an example tour gets new ones when none are left.
            foreach (var (demo, input) in group.Where(tour => tour.Demo.WeeklyAt is not null))
            {
                var today = PartnerVisibility.AmmanToday();
                var tour = await db.TourPackages.SingleOrDefaultAsync(row => row.PartnerId == guide.Id && row.Name == input.Name && row.FixedDates && row.Status == "active");
                if (tour is null || await db.TourDepartures.AnyAsync(row => row.TourId == tour.ListingId && row.StartsOn > today)) continue;
                var saturday = today.AddDays(7 + (6 - (int)today.DayOfWeek));
                await service.AddDatesAsync(guide, new(tour.ListingId, saturday, demo.WeeklyAt, input.MaxGroup, 2, 8), default);
                await db.SaveChangesAsync();
            }
        }
        return added;
    }
}
