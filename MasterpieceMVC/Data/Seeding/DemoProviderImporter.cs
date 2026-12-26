using MasterpieceMVC.Services.Matching;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Partners;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data.Seeding;

/// <summary>
/// Development only. Imports Data/Seeding/Fixtures/providers.json into the database:
/// destinations become places; every other provider becomes a user, an approved application, a published partner
/// with hours, tags, photos, listings and a yearly subscription. Safe to run again: existing ones are skipped.
/// <code>dotnet run --project MasterpieceMVC -- --import-demo-providers</code>
/// </summary>
public static partial class DemoProviderImporter
{
    public const string Flag = "--import-demo-providers";

    private static readonly string[] Weekdays = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    public static async Task RunAsync(IServiceProvider services, string contentRootPath)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatherDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var admin = (await users.GetUsersInRoleAsync(AppRoles.Admin)).OrderBy(u => u.Id).FirstOrDefault()
            ?? throw new InvalidOperationException("No admin exists. Set AdminSeed:Email and AdminSeed:Password in user-secrets first.");

        var providers = ReadProviders(Path.Combine(contentRootPath, "Data", "Seeding", "Fixtures", "providers.json"));
        var cities = await db.Cities.AsNoTracking().ToListAsync();
        var tagIdsByName = (await db.Tags.AsNoTracking().ToListAsync())
            .GroupBy(t => t.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(t => t.Id).ToList(), StringComparer.OrdinalIgnoreCase);

        var today = PartnerVisibility.AmmanToday();
        var now = DateTime.UtcNow;
        var added = new SortedDictionary<string, int>();
        void Count(string table, int rows = 1) => added[table] = added.GetValueOrDefault(table) + rows;
        int skipped = 0;

        foreach (var provider in providers)
        {
            if (provider.Destination)
            {
                if (await db.Places.AnyAsync(p => p.Name == provider.Name)) { skipped++; continue; }
                ImportPlace(db, provider, cities, tagIdsByName, admin.Id, Count);
                await db.SaveChangesAsync();
                continue;
            }

            if (await users.FindByEmailAsync(provider.Email) is not null) { skipped++; continue; }

            await using var transaction = await db.Database.BeginTransactionAsync();
            var owner = new ApplicationUser
            {
                FullName = Cut(provider.Name, 100)!,
                Email = provider.Email,
                UserName = provider.Email,
                EmailConfirmed = true,
                Status = UserStatuses.Active
            };
            var created = await users.CreateAsync(owner, RandomPassword());
            if (!created.Succeeded)
                throw new InvalidOperationException($"{provider.Email}: " + string.Join(" ", created.Errors.Select(e => e.Description)));
            Count("users");

            ImportPartner(db, provider, owner, cities, tagIdsByName, admin.Id, today, now, Count);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        var attributes = await ApplyAttributesAsync(db, contentRootPath, providers, tagIdsByName);
        if (attributes > 0) added["attributes_updated"] = attributes;
        var tours = await ImportToursAsync(db, contentRootPath);
        if (tours > 0) added["tour_packages"] = tours;
        var items = await ImportCataloguesAsync(db, contentRootPath);
        if (items > 0) added["event_features"] = items;

        Console.WriteLine($"Demo providers: {providers.Count} in file, {skipped} already imported (skipped).");
        Console.WriteLine("Rows added per table:");
        foreach (var (table, rows) in added) Console.WriteLine($"  {table,-22} {rows}");
        if (added.Count == 0) Console.WriteLine("  (none)");
    }

    // ---------- what each example place states about itself ----------

    /// <summary>
    /// Gives the example places the attributes that groups can wish for. The older example data had the same few tags
    /// everywhere. A place whose tags were changed by someone (in the partner portal or by an admin) is left alone.
    /// </summary>
    private static async Task<int> ApplyAttributesAsync(GatherDbContext db, string contentRootPath, List<ProviderJson> providers,
        Dictionary<string, List<int>> tagIdsByName)
    {
        var file = Path.Combine(contentRootPath, "Data", "Seeding", "Fixtures", "attributes.json");
        var wanted = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(await File.ReadAllTextAsync(file))!;
        string[] kinds = ["cuisine", "atmosphere", "setting", "activity", "intensity", "theme", "style", "walking", "access"];
        string[] newKinds = ["style", "walking", "access"];
        var tags = await db.Tags.Where(tag => tag.IsSystem && kinds.Contains(tag.Kind)).ToListAsync();
        var ids = tags.ToDictionary(tag => tag.Id, tag => tag.Name);
        var newIds = tags.Where(tag => newKinds.Contains(tag.Kind)).Select(tag => tag.Id).ToHashSet();
        // Rows from before these kinds existed simply lack them, which is not a change by hand.
        bool Untouched(HashSet<int> now, HashSet<int> original) =>
            now.Except(newIds).ToHashSet().SetEquals(original.Except(newIds)) && now.Where(newIds.Contains).All(original.Contains);
        var updated = 0;
        foreach (var provider in providers.Where(provider => wanted.ContainsKey(provider.Name)))
        {
            var before = TagIds(tagIdsByName, provider.Tags, provider.Workspace?.Profile?.Tags, provider.Workspace?.Profile?.Cuisine)
                .Where(ids.ContainsKey).ToHashSet();
            var after = ids.Where(tag => wanted[provider.Name].Contains(tag.Value)).Select(tag => tag.Key).ToHashSet();
            if (provider.Destination)
            {
                var place = await db.Places.Include(row => row.PlaceTags).FirstOrDefaultAsync(row => row.Name == provider.Name);
                if (place is null || !Untouched(place.PlaceTags.Select(tag => tag.TagId).Where(ids.ContainsKey).ToHashSet(), before)) continue;
                foreach (var old in place.PlaceTags.Where(tag => ids.ContainsKey(tag.TagId) && !after.Contains(tag.TagId)).ToList()) place.PlaceTags.Remove(old);
                foreach (var id in after.Except(place.PlaceTags.Select(tag => tag.TagId)).ToList()) place.PlaceTags.Add(new PlaceTag { TagId = id });
            }
            else
            {
                var partner = await db.Partners.Include(row => row.PartnerTags).FirstOrDefaultAsync(row => row.Owner.Email == provider.Email);
                if (partner is null || !Untouched(partner.PartnerTags.Select(tag => tag.TagId).Where(ids.ContainsKey).ToHashSet(), before)) continue;
                foreach (var old in partner.PartnerTags.Where(tag => ids.ContainsKey(tag.TagId) && !after.Contains(tag.TagId)).ToList()) partner.PartnerTags.Remove(old);
                foreach (var id in after.Except(partner.PartnerTags.Select(tag => tag.TagId)).ToList()) partner.PartnerTags.Add(new PartnerTag { TagId = id });
            }
            updated++;
        }
        await db.SaveChangesAsync();
        return updated;
    }

    // ---------- destinations → places ----------

    private static void ImportPlace(GatherDbContext db, ProviderJson provider, List<City> cities,
        Dictionary<string, List<int>> tagIdsByName, int adminId, Action<string, int> count)
    {
        var profile = provider.Workspace?.Profile;
        var place = new Place
        {
            Name = Cut(provider.Name, 120)!,
            Kind = "destination",
            Category = Cut(provider.Category, 80) ?? "",
            Description = Cut(provider.Description, 1000),
            CityId = FindCity(cities, provider.City)?.Id,
            Area = Cut(provider.Area, 140) ?? "",
            PriceLabel = Cut(profile?.Price, 60),
            PriceFrom = CataloguePrice.IsExplicitlyFree(profile?.Price)
                ? 0 : FirstNumber(profile?.Price) is > 0 and var price ? price : null,
            Status = "live",
            AddedBy = adminId
        };
        db.Places.Add(place);
        count("places", 1);

        foreach (var tagId in TagIds(tagIdsByName, provider.Tags, profile?.Tags))
            db.PlaceTags.Add(new PlaceTag { Place = place, TagId = tagId });
        count("place_tags", TagIds(tagIdsByName, provider.Tags, profile?.Tags).Count);

        var photos = Photos(provider);
        foreach (var photo in photos) { photo.Place = place; db.GalleryPhotos.Add(photo); }
        count("gallery_photos", photos.Count);
    }

    // ---------- the other providers → partner and everything it owns ----------

    private static void ImportPartner(GatherDbContext db, ProviderJson provider, ApplicationUser owner, List<City> cities,
        Dictionary<string, List<int>> tagIdsByName, int adminId, DateOnly today, DateTime now, Action<string, int> count)
    {
        var workspace = provider.Workspace ?? new WorkspaceJson();
        var profile = workspace.Profile ?? new ProfileJson();
        var type = provider.Type;
        var isGuide = type == "guide";
        var city = FindCity(cities, provider.City)
            ?? throw new InvalidOperationException($"{provider.Name}: city '{provider.City}' is not in the cities table.");
        var phone = Cut(profile.Phone, 20) ?? "";
        var area = Cut(provider.Area, 140);
        var mapUrl = "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString($"{provider.Name}, {provider.Area}");
        var priceRange = PriceRange(FirstNumber(profile.Price ?? workspace.Service?.Pricing));
        var minGroup = (short?)profile.MinGroup;
        var maxGroup = (short?)profile.MaxGroup;
        var seats = (short?)profile.Capacity?.Seats;

        var application = new PartnerApplication
        {
            UserId = owner.Id,
            PartnerType = type,
            Status = "approved",
            OwnerName = Cut(provider.Name, 100)!,
            BusinessName = Cut(provider.Name, 120)!,
            Email = provider.Email,
            Phone = phone,
            Whatsapp = isGuide ? phone : null,
            CityId = city.Id,
            Area = area,
            MapUrl = mapUrl,
            PriceRange = priceRange,
            GroupSize = maxGroup switch { null => null, <= 6 => "up_to_6", <= 15 => "7_to_15", _ => "16_plus" },
            Answers = "{}",
            ConsentedAt = now,
            SubmittedAt = now,
            ReviewedBy = adminId,
            ReviewedAt = now
        };
        db.PartnerApplications.Add(application);
        count("partner_applications", 1);

        var partner = new Partner
        {
            Application = application,
            OwnerId = owner.Id,
            PartnerType = type,
            Status = "active",
            IsPublished = true,
            SetupStep = 4,
            SetupDoneAt = now,
            Name = Cut(profile.Name ?? provider.Name, 120)!,
            Tagline = Cut(profile.Tagline, 140),
            Description = Cut(profile.Description ?? provider.Description, 2000),
            Category = Cut(profile.Category ?? provider.Category, 80),
            PriceRange = priceRange,
            CityId = city.Id,
            Area = area,
            Landmark = Cut(profile.Landmark, 140),
            MapUrl = mapUrl,
            Email = profile.Email ?? provider.Email,
            Phone = phone,
            Whatsapp = isGuide ? phone : null,
            ExperienceYears = (byte?)profile.Experience,
            MinGroup = minGroup,
            MaxGroup = maxGroup,
            // CK_partners_seats: total_seats >= max_group.
            TotalSeats = seats is not null && (maxGroup is null || seats >= maxGroup) ? seats : null,
            CreatedAt = now
        };
        db.Partners.Add(partner);
        count("partners", 1);

        db.PartnerSubscriptions.Add(new PartnerSubscription
        {
            Partner = partner,
            PlanCode = "yearly",
            Price = 150,
            PaymentReference = "DEMO-IMPORT",
            Status = "active",
            StartsOn = today,
            EndsOn = today.AddYears(1).AddDays(-1),
            ReviewedBy = adminId,
            ReviewedAt = now,
            CreatedAt = now
        });
        count("partner_subscriptions", 1);

        foreach (var hour in profile.Hours ?? [])
        {
            var weekday = Array.IndexOf(Weekdays, hour.Day);
            if (weekday < 0) continue;
            var open = ParseTime(hour.Open);
            var close = ParseTime(hour.Close);
            var closed = hour.Closed || open is null || close is null || open == close;
            db.PartnerHours.Add(new PartnerHour
            {
                Partner = partner,
                Weekday = (byte)weekday,
                IsClosed = closed,
                OpensAt = closed ? null : open,
                ClosesAt = closed ? null : close
            });
            count("partner_hours", 1);
        }

        var tagIds = TagIds(tagIdsByName, provider.Tags, profile.Tags, profile.Cuisine);
        foreach (var tagId in tagIds) db.PartnerTags.Add(new PartnerTag { Partner = partner, TagId = tagId });
        count("partner_tags", tagIds.Count);

        var photos = Photos(provider);
        foreach (var photo in photos) { photo.Partner = partner; db.GalleryPhotos.Add(photo); }
        count("gallery_photos", photos.Count);

        // Menu: categories, then one listing per dish.
        if (workspace.Menu is { } menu)
        {
            var categories = new Dictionary<string, MenuCategory>();
            short order = 0;
            foreach (var category in menu.Categories ?? [])
            {
                var row = new MenuCategory { Partner = partner, Name = Cut(category.Name, 60)!, SortOrder = order++ };
                categories[category.Id] = row;
                db.MenuCategories.Add(row);
                count("menu_categories", 1);
            }
            // The demo file gives every restaurant the same template menu, so every option showed the
            // same "About 5.93 JD". Scale each menu so its average matches the middle of the restaurant's own
            // stated range ("12–20 JD pp" -> 16). No stated range: the template prices stay as they are.
            var template = (menu.Items ?? []).Where(i => i.Price > 0).Select(i => i.Price).DefaultIfEmpty().Average();
            var factor = MenuScale(profile?.Price, template);
            foreach (var item in menu.Items ?? [])
            {
                if (item.Price <= 0 || !categories.TryGetValue(item.Cat ?? "", out var category)) continue;   // CK_menu_items_price
                var listing = new Listing { Partner = partner, Kind = "menu_item", Moderation = "visible", CreatedAt = now };
                db.Listings.Add(listing);
                db.MenuItems.Add(new MenuItem
                {
                    Listing = listing,
                    Partner = partner,
                    Category = category,
                    Name = Cut(item.Name, 120)!,
                    Description = Cut(item.Desc, 500),
                    Price = Math.Max(0.5m, Math.Round(item.Price * factor * 2, MidpointRounding.AwayFromZero) / 2),
                    PhotoUrl = Cut(AssetUrl(item.Url), 500),
                    IsSoldOut = item.SoldOut
                });
                count("listings", 1);
                count("menu_items", 1);
            }
        }

        // Activities and their sessions, moved into the next 21 days.
        var activities = new Dictionary<string, Activity>();
        var coverUrl = Cut(AssetUrl((provider.Photos ?? []).FirstOrDefault(p => p.Cover)?.Url), 500);
        foreach (var item in workspace.Activities ?? [])
        {
            var listing = new Listing { Partner = partner, Kind = "activity", Moderation = "visible", CreatedAt = now };
            db.Listings.Add(listing);
            var min = (short)Math.Max(1, item.MinGroup);
            var activity = new Activity
            {
                Listing = listing,
                Name = Cut(item.Name, 120)!,
                Category = Cut(item.Category, 80) ?? "",
                Description = Cut(item.Desc, 1000) ?? "",
                Price = Math.Max(0, item.Price),
                DurationMinutes = (short)(item.Duration > 0 ? item.Duration : 90),
                MinGroup = min,
                MaxGroup = (short)Math.Max(min, item.MaxGroup),
                MinAge = (byte)Math.Clamp(item.MinAge, 0, 255),
                VisitMode = item.Mode == "Scheduled sessions" ? "scheduled" : "ask_first",
                PhotoUrl = coverUrl,
                Status = item.Status == "paused" ? "paused" : "active"
            };
            activities[item.Id] = activity;
            db.Activities.Add(activity);
            count("listings", 1);
            count("activities", 1);
        }

        var sessions = (workspace.Sessions ?? []).Where(s => activities.ContainsKey(s.ActivityId ?? "")).ToList();
        if (sessions.Count > 0)
        {
            var dates = sessions.Select(s => DateOnly.ParseExact(s.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture)).ToList();
            var first = dates.Min();
            // Whole weeks keep each session's weekday; the earliest lands on or after today.
            var weeks = first >= today ? 0 : (int)Math.Ceiling((today.DayNumber - first.DayNumber) / 7.0);
            for (var i = 0; i < sessions.Count; i++)
            {
                var date = dates[i].AddDays(7 * weeks);
                while (date > today.AddDays(20)) date = date.AddDays(-21);   // three weeks back: same weekday
                var capacity = (short)Math.Max(1, sessions[i].Capacity);
                db.ActivitySessions.Add(new ActivitySession
                {
                    Activity = activities[sessions[i].ActivityId!],
                    SessionDate = date,
                    StartTime = ParseTime(sessions[i].Time) ?? new TimeOnly(18, 0),
                    Capacity = capacity,
                    SeatsBooked = (short)Math.Clamp(sessions[i].Booked, 0, capacity),
                    Status = sessions[i].Status == "cancelled" ? "cancelled" : "open"
                });
                count("activity_sessions", 1);
            }
        }

        // Guides and event managers: one service listing.
        if (workspace.Service is { } service && type is "guide" or "events")
        {
            var listing = new Listing { Partner = partner, Kind = "service", Moderation = "visible", CreatedAt = now };
            db.Listings.Add(listing);
            db.PartnerServices.Add(new PartnerService
            {
                Listing = listing,
                Partner = partner,
                CoverageArea = Cut(service.Area, 300),
                Scope = Cut(service.Scope, 2000) ?? "",
                Pricing = Cut(service.Pricing, 300),
                Availability = Cut(service.Availability, 300) ?? "",
                IsActive = service.Active
            });
            count("listings", 1);
            count("partner_services", 1);
        }
    }

    // ---------- reading the file ----------

    private static List<ProviderJson> ReadProviders(string path)
    {
        using var stream = File.OpenRead(path);
        var file = JsonSerializer.Deserialize<ProviderFile>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return file?.Providers ?? throw new InvalidOperationException("The demo fixture has no providers.");
    }

    // ---------- helpers ----------

    private static City? FindCity(List<City> cities, string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        return cities.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? cities.FirstOrDefault(c => c.Name.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase));   // "Wadi Musa (Petra)"
    }

    private static List<int> TagIds(Dictionary<string, List<int>> tagIdsByName, params List<string>?[] lists) =>
        lists.SelectMany(list => list ?? [])
            .SelectMany(name => tagIdsByName.TryGetValue(name.Trim(), out var ids) ? ids : [])
            .Distinct()
            .ToList();

    private static List<GalleryPhoto> Photos(ProviderJson provider)
    {
        var photos = new List<GalleryPhoto>();
        var coverTaken = false;
        short order = 0;
        foreach (var photo in provider.Photos ?? [])
        {
            var url = Cut(AssetUrl(photo.Url), 500);
            if (url is null) continue;
            var cover = photo.Cover && !coverTaken;   // one cover per owner (unique index)
            coverTaken |= cover;
            photos.Add(new GalleryPhoto
            {
                Url = url,
                Scene = Cut(photo.Kind, 20),
                Palette = Cut(photo.Palette, 20),
                Caption = Cut(photo.Caption, 120),
                IsCover = cover,
                SortOrder = order++
            });
        }
        return photos;
    }

    /// <summary>"../../assets/img/x.jpg" → "/assets/img/x.jpg", so the URL works from any page.</summary>
    private static string? AssetUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        while (url.StartsWith("../", StringComparison.Ordinal)) url = url[3..];
        return url.StartsWith("http", StringComparison.OrdinalIgnoreCase) || url.StartsWith('/') ? url : "/" + url;
    }

    /// <summary>"12–20 JD pp" → 12, "3 JD entry" → 3, "Free entry" → 0, nothing → null.</summary>
    private static decimal? FirstNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var match = NumberPattern().Match(text);
        if (match.Success) return decimal.Parse(match.Value, CultureInfo.InvariantCulture);
        return text.Contains("free", StringComparison.OrdinalIgnoreCase) ? 0 : null;
    }

    /// <summary>Factor that moves a template menu's average to the middle of a stated "12–20 JD pp" range.</summary>
    internal static decimal MenuScale(string? statedRange, decimal templateAverage)
    {
        if (templateAverage <= 0 || string.IsNullOrWhiteSpace(statedRange)) return 1;
        var numbers = NumberPattern().Matches(statedRange).Select(m => decimal.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
        if (numbers.Count == 0 || numbers.Any(n => n <= 0)) return 1;
        var middle = numbers.Count == 1 ? numbers[0] : (numbers[0] + numbers[1]) / 2;
        return middle / templateAverage;
    }

    private static string? PriceRange(decimal? price) => price switch
    {
        null => null,
        < 8 => "low",
        <= 15 => "medium",
        _ => "high"
    };

    private static TimeOnly? ParseTime(string? text) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

    private static string? Cut(string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        return text.Length <= max ? text : text[..max];
    }

    /// <summary>A long random password nobody knows. Owners set their own with "Forgot password".</summary>
    private static string RandomPassword() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) + "Aa1";

    [GeneratedRegex(@"\d+(\.\d+)?")]
    private static partial Regex NumberPattern();

    // ---------- the JSON shape (only the fields we import) ----------

    private sealed class ProviderFile { public List<ProviderJson>? Providers { get; set; } }

    private sealed class ProviderJson
    {
        public string Id { get; set; } = "";
        public string Type { get; set; } = "";
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string? City { get; set; }
        public string? Area { get; set; }
        public string? Category { get; set; }
        public string? Description { get; set; }
        public List<string>? Tags { get; set; }
        public bool Destination { get; set; }
        public List<PhotoJson>? Photos { get; set; }
        public WorkspaceJson? Workspace { get; set; }
    }

    private sealed class PhotoJson
    {
        public string? Url { get; set; }
        public string? Caption { get; set; }
        public bool Cover { get; set; }
        public string? Kind { get; set; }
        public string? Palette { get; set; }
    }

    private sealed class WorkspaceJson
    {
        public ProfileJson? Profile { get; set; }
        public ServiceJson? Service { get; set; }
        public MenuJson? Menu { get; set; }
        public List<ActivityJson>? Activities { get; set; }
        public List<SessionJson>? Sessions { get; set; }
    }

    private sealed class ProfileJson
    {
        public string? Name { get; set; }
        public string? Tagline { get; set; }
        public string? Description { get; set; }
        public string? Category { get; set; }
        public string? Landmark { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Price { get; set; }
        public List<string>? Tags { get; set; }
        public List<string>? Cuisine { get; set; }
        public int? MinGroup { get; set; }
        public int? MaxGroup { get; set; }
        public int? Experience { get; set; }
        public List<HourJson>? Hours { get; set; }
        public CapacityJson? Capacity { get; set; }
    }

    private sealed class HourJson
    {
        public string Day { get; set; } = "";
        public string? Open { get; set; }
        public string? Close { get; set; }
        public bool Closed { get; set; }
    }

    private sealed class CapacityJson { public int? Seats { get; set; } }

    private sealed class ServiceJson
    {
        public string? Area { get; set; }
        public string? Scope { get; set; }
        public string? Pricing { get; set; }
        public string? Availability { get; set; }
        public bool Active { get; set; } = true;
    }

    private sealed class MenuJson
    {
        public List<MenuCategoryJson>? Categories { get; set; }
        public List<MenuItemJson>? Items { get; set; }
    }

    private sealed class MenuCategoryJson
    {
        public string Id { get; set; } = "";
        public string? Name { get; set; }
    }

    private sealed class MenuItemJson
    {
        public string? Cat { get; set; }
        public string? Name { get; set; }
        public decimal Price { get; set; }
        public string? Desc { get; set; }
        public bool SoldOut { get; set; }
        public string? Url { get; set; }
    }

    private sealed class ActivityJson
    {
        public string Id { get; set; } = "";
        public string? Name { get; set; }
        public string? Category { get; set; }
        public string? Desc { get; set; }
        public decimal Price { get; set; }
        public int Duration { get; set; }
        public int MinGroup { get; set; }
        public int MaxGroup { get; set; }
        public int MinAge { get; set; }
        public string? Status { get; set; }
        public string? Mode { get; set; }
    }

    private sealed class SessionJson
    {
        public string? ActivityId { get; set; }
        public string Date { get; set; } = "";
        public string? Time { get; set; }
        public int Capacity { get; set; }
        public int Booked { get; set; }
        public string? Status { get; set; }
    }
}
