using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace MasterpieceMVC.Services.Partners;

public sealed class HubService(GatherDbContext db, ListingService listings, SubscriptionService subscriptions, EventProfileService events, IWebHostEnvironment environment, ILogger<HubService> logger)
{
    public const int PhotoLimit = 5 * 1024 * 1024;
    public const string PublishGateMessage = "Your listing can go live once your subscription is active.";

    public static string SubscriptionUrl(int partnerId) => $"/pages/partners/subscription.html?partner={partnerId}";
    private static readonly string[] Days = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];

    public Task<Partner?> FindOwnedAsync(int partnerId, int userId, CancellationToken token) =>
        db.Partners.AsNoTracking().SingleOrDefaultAsync(row => row.Id == partnerId && row.OwnerId == userId, token);

    // Serialize this hub's writes for one partner, including concurrent first cover selections.
    public async Task<RoomResult> WriteAsync(int partnerId, int userId, Func<Partner, Task<RoomResult>> change, CancellationToken token,
        string? inactiveMessage = null)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var partner = await db.Partners.FromSqlInterpolated(
            $"SELECT * FROM partners WITH (UPDLOCK) WHERE id = {partnerId} AND owner_id = {userId}").SingleOrDefaultAsync(token);
        if (partner is null) return RoomResult.NotFound;
        if (partner.Status != "active") return RoomResult.Forbidden(inactiveMessage ?? "Your partner account is read-only.");
        var committed = false;
        try
        {
            var result = await change(partner);
            if (result.Outcome != RoomOutcome.Ok) return result;

            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            committed = true;
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            return RoomResult.Conflict("This workspace changed. Refresh and try again.");
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 or 547 })
        {
            logger.LogInformation(error, "Conflicting update for partner {PartnerId}", partnerId);
            return RoomResult.Conflict("A related record changed or still uses this item. Refresh and try again.");
        }
        finally
        {
            foreach (var path in committed ? retiredPhotos : newPhotos)
            {
                try { File.Delete(path); }
                catch (IOException error) { logger.LogWarning(error, "Could not remove an unused hub image."); }
                catch (UnauthorizedAccessException error) { logger.LogWarning(error, "Could not remove an unused hub image."); }
            }
        }
    }

    private readonly List<string> newPhotos = [];
    private readonly List<string> retiredPhotos = [];

    public async Task<object> WorkspaceAsync(Partner partner, CancellationToken token)
    {
        var tags = await db.PartnerTags.Where(row => row.PartnerId == partner.Id)
            .Select(row => new { row.Tag.Kind, row.Tag.Name }).OrderBy(row => row.Name).ToListAsync(token);
        string[] Names(string kind) => tags.Where(row => row.Kind == kind).Select(row => row.Name).ToArray();
        var city = await db.Cities.Where(row => row.Id == partner.CityId).Select(row => row.Name).SingleAsync(token);
        var hours = await db.PartnerHours.AsNoTracking().Where(row => row.PartnerId == partner.Id).ToDictionaryAsync(row => row.Weekday, token);
        var photos = await db.GalleryPhotos.Where(row => row.PartnerId == partner.Id).OrderBy(row => row.SortOrder).ThenBy(row => row.Id)
            .Select(row => new { id = row.Id.ToString(), row.Url, kind = row.Scene, row.Palette, row.Caption, cover = row.IsCover }).ToListAsync(token);
        var notices = await db.Notifications.Where(row => row.PartnerId == partner.Id && row.UserId == partner.OwnerId && row.Kind == "partner_notice")
            .OrderByDescending(row => row.CreatedAt).Select(row => new { id = row.Id.ToString(),
                text = row.Detail == null ? row.Title : row.Title + ": " + row.Detail, read = row.ReadAt != null }).ToListAsync(token);
        var requests = await db.PartnerRequests.Where(row => row.PartnerId == partner.Id).OrderByDescending(row => row.CreatedAt)
            .Select(row => new { row.Id, from = row.RequestedByUser.FullName, room = row.Room.Name, row.GroupSize,
                row.RequestedDate, row.RequestedTime, row.TotalBudget, row.Note, row.Status, row.SessionId,
                held = row.SessionBooking != null && row.SessionBooking.ReleasedAt == null,
                replies = row.RequestMessages.Where(message => message.Side == "partner").OrderBy(message => message.CreatedAt).Select(message => message.Body).ToList(),
                messages = row.RequestMessages.Where(message => message.Side == "group").OrderBy(message => message.CreatedAt).Select(message => message.Body).ToList() })
            .ToListAsync(token);
        var listingData = await listings.ReadAsync(partner, token);
        var subscription = await subscriptions.MineAsync(partner.Id, partner.OwnerId, token);
        var eventProfile = partner.PartnerType == "events" ? await events.SectionsAsync(partner.Id, true, token) : null;
        return new
        {
            partnerId = partner.Id, requestId = partner.ApplicationId.ToString(), type = partner.PartnerType,
            readOnly = partner.Status != "active", published = partner.IsPublished, suspensionReason = partner.SuspensionReason,
            setup = new { step = Math.Min(partner.SetupStep, (byte)4), done = partner.SetupStep == 5 || partner.SetupDoneAt.HasValue, error = "" },
            profile = new
            {
                partner.Name, tagline = partner.Tagline ?? "", description = partner.Description ?? "", city,
                area = partner.Area ?? "", streetAddress = partner.StreetAddress ?? "", landmark = partner.Landmark ?? "",
                partner.Phone, partner.Email, whatsapp = partner.Whatsapp ?? "", mapLocation = partner.MapUrl ?? "",
                mapCoordinates = partner.Latitude is { } lat && partner.Longitude is { } lng ? new { latitude = lat, longitude = lng } : null,
                category = partner.Category ?? "", experience = partner.ExperienceYears, partner.MinGroup, partner.MaxGroup,
                capacity = partner.PartnerType == "restaurant" ? new { partner.MinGroup, partner.MaxGroup, seats = partner.TotalSeats } : null,
                price = partner.PriceRange switch { "low" => "$ · under 8 JD", "high" => "$$$ · 18 JD+", _ => "$$ · 8–18 JD" },
                cuisine = Names("cuisine"), dietary = Names("dietary"), atmosphere = Names("atmosphere"),
                environment = Names("setting"), intensity = Names("intensity"), languages = Names("language"),
                expertise = Names("expertise"), tags = Names("detail"),
                hours = partner.PartnerType == "guide" ? null : Days.Select((name, index) =>
                {
                    var row = hours.GetValueOrDefault((byte)index);
                    return new { day = name, closed = row?.IsClosed ?? true, open = Clock(row?.OpensAt),
                        close = Clock(row?.ClosesAt), rooftopOpen = Clock(row?.RooftopOpensAt) };
                }).ToArray()
            },
            gallery = photos, notices,
            inquiries = requests.Select(row => new { id = row.Id.ToString(), row.from, row.room, size = row.GroupSize,
                date = row.RequestedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), time = Clock(row.RequestedTime),
                budget = row.TotalBudget, budgetScope = "total", row.Note, status = RequestStatus(row.Status),
                unitId = row.SessionId?.ToString(), row.held, row.replies, row.messages }),
            settings = new { partner.AcceptGroups, partner.EmailAlerts, partner.AutoReply, partner.ShowPrices, bookingLink = partner.BookingUrl ?? "" },
            listingData.Menu, listingData.Activities, listingData.Sessions, listingData.Offers, listingData.Service,
            listingData.Destinations,
            packages = Array.Empty<object>(), programs = Array.Empty<object>(), departures = Array.Empty<object>(),
            counts = new { listings = listingData.Count, requests = requests.Count },
            eventProfile,
            subscriptionState = subscription?.State,
            publishGate = new { message = PublishGateMessage, subscriptionUrl = SubscriptionUrl(partner.Id) }
        };
    }

    public async Task<RoomResult> ProfileAsync(Partner partner, HubProfileInput input, CancellationToken token)
    {
        if (partner.PartnerType == "events") return RoomResult.NotFound;
        if (input.PriceRange is not (null or "low" or "medium" or "high")) return RoomResult.Invalid("Choose a price range.");
        var contact = new EventAboutInput(input.Name, input.Email, input.Phone, input.Whatsapp, input.City, input.Area,
            input.StreetAddress, input.MapLocation, input.Latitude, input.Longitude);
        var result = await SaveContactAsync(partner, contact, token);
        if (result.Outcome != RoomOutcome.Ok) return result;

        partner.Tagline = Clean(input.Tagline);
        partner.Description = Clean(input.Description);
        partner.Landmark = Clean(input.Landmark);
        partner.Category = Clean(input.Category);
        partner.PriceRange = input.PriceRange;
        partner.ExperienceYears = input.Experience;
        return RoomResult.Ok;
    }

    public async Task<RoomResult> SaveContactAsync(Partner partner, EventAboutInput input, CancellationToken token)
    {
        var cities = await db.Cities.Where(row => row.Name == input.City.Trim()).Select(row => row.Id).Take(2).ToListAsync(token);
        if (cities.Count != 1) return RoomResult.Invalid("Choose a city in Gather.");
        if (!IsHttps(input.MapLocation) || input.Latitude is < -90 or > 90 || input.Longitude is < -180 or > 180 ||
            input.Latitude.HasValue != input.Longitude.HasValue)
            return RoomResult.Invalid("Enter a valid HTTPS map link or coordinates.");

        partner.Name = input.Name.Trim();
        partner.CityId = cities[0];
        partner.Area = Clean(input.Area);
        partner.StreetAddress = Clean(input.StreetAddress);
        partner.Phone = input.Phone.Trim();
        partner.Email = input.Email.Trim();
        partner.Whatsapp = Clean(input.Whatsapp);
        partner.MapUrl = Clean(input.MapLocation);
        partner.Latitude = input.Latitude;
        partner.Longitude = input.Longitude;
        return RoomResult.Ok;
    }

    public static RoomResult Capacity(Partner partner, HubCapacityInput input)
    {
        if (input.MinGroup is < 1 || input.MaxGroup is < 1 || input.Seats is < 1 ||
            input.MaxGroup < input.MinGroup || input.Seats < input.MaxGroup)
            return RoomResult.Invalid("Enter valid group sizes and enough total seats for your largest group.");
        partner.MinGroup = input.MinGroup;
        partner.MaxGroup = input.MaxGroup;
        partner.TotalSeats = input.Seats;
        return RoomResult.Ok;
    }

    public async Task<RoomResult> HoursAsync(Partner partner, HubHoursInput input, CancellationToken token)
    {
        if (partner.PartnerType == "guide") return RoomResult.NotFound;
        if (input.Hours.Any(row => row is null || row.Weekday > 6 || (!row.Closed &&
            (row.Open is null || row.Close is null || row.Open == row.Close))) ||
            input.Hours.Select(row => row.Weekday).Distinct().Count() != input.Hours.Length)
            return RoomResult.Invalid("Each open day needs different opening and closing times.");

        var existing = await db.PartnerHours.Where(row => row.PartnerId == partner.Id).ToDictionaryAsync(row => row.Weekday, token);
        foreach (var item in input.Hours)
        {
            if (!existing.TryGetValue(item.Weekday, out var row))
            {
                row = new PartnerHour { PartnerId = partner.Id, Weekday = item.Weekday };
                db.PartnerHours.Add(row);
            }
            row.IsClosed = item.Closed;
            row.OpensAt = item.Closed ? null : item.Open;
            row.ClosesAt = item.Closed ? null : item.Close;
            row.RooftopOpensAt = !item.Closed && partner.PartnerType == "restaurant" ? item.RooftopOpen : null;
        }
        return RoomResult.Ok;
    }

    public async Task<RoomResult> TagsAsync(Partner partner, HubTagsInput input, CancellationToken token)
    {
        var allowed = partner.PartnerType switch
        {
            "restaurant" => new[] { "cuisine", "dietary", "atmosphere", "setting", "detail" },
            "activity" => ["setting", "intensity", "detail"],
            "guide" => ["language", "expertise", "detail"],
            _ => []
        };
        if (!allowed.Contains(input.Kind)) return RoomResult.Invalid("Choose a supported tag group.");

        var tags = await listings.ResolveTagsAsync(input.Kind, input.Names, token);
        if (tags is null) return RoomResult.Invalid("Enter tags of 1–60 characters.");
        var existing = await db.PartnerTags.Where(row => row.PartnerId == partner.Id && row.Tag.Kind == input.Kind).ToListAsync(token);
        var retained = tags.Select(tag => tag.Id).Where(id => id != 0).ToHashSet();
        db.PartnerTags.RemoveRange(existing.Where(row => !retained.Contains(row.TagId)));
        foreach (var tag in tags.Where(tag => tag.Id == 0 || existing.All(row => row.TagId != tag.Id)))
            db.PartnerTags.Add(new PartnerTag { PartnerId = partner.Id, Tag = tag });
        return RoomResult.Ok;
    }

    public static RoomResult Settings(Partner partner, HubSettingsInput input)
    {
        if (!IsHttps(input.BookingLink)) return RoomResult.Invalid("Enter a valid HTTPS booking link.");
        partner.EmailAlerts = input.EmailAlerts;
        partner.AutoReply = input.AutoReply;
        partner.ShowPrices = input.ShowPrices;
        partner.BookingUrl = Clean(input.BookingLink);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> PublishAsync(Partner partner, CancellationToken token)
    {
        var today = PartnerVisibility.AmmanToday();
        var canPublish = partner.Status == "active" && await db.Partners.AnyAsync(row => row.Id == partner.Id &&
            row.Application.Status == "approved" && row.PartnerSubscriptions.Any(subscription =>
                subscription.Status == "active" && subscription.StartsOn <= today && subscription.EndsOn >= today), token);
        if (!canPublish) return RoomResult.Forbidden(PublishGateMessage);

        if (!partner.IsPublished && partner.PartnerType != "events")
        {

            if (partner.Description?.Trim().Length < 40 || string.IsNullOrWhiteSpace(partner.Description) ||
                await db.GalleryPhotos.CountAsync(row => row.PartnerId == partner.Id, token) < 3)
                return RoomResult.Invalid("Add a story of at least 40 characters and three gallery photos before publishing.");

            var visible = db.Listings.Where(row => row.PartnerId == partner.Id && row.Moderation == "visible");
            var ready = partner.PartnerType switch
            {
                "restaurant" => await visible.CountAsync(row => row.MenuItem != null, token) >= 5,
                "activity" => await visible.AnyAsync(row => row.Activity != null && row.Activity.Status == "active", token),
                "guide" => await visible.AnyAsync(row => row.GuidePlace != null, token),
                _ => false
            };
            if (!ready) return RoomResult.Invalid("Complete the required listings before publishing.");
        }
        partner.IsPublished = true;
        partner.SetupDoneAt ??= DateTime.UtcNow;
        partner.SetupStep = 5;
        return RoomResult.Ok;
    }

    public async Task<RoomResult> PauseAsync(int partnerId, int userId, CancellationToken token)
    {
        var count = await db.Partners.Where(row => row.Id == partnerId && row.OwnerId == userId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.IsPublished, false), token);
        return count == 1 ? RoomResult.Ok : RoomResult.NotFound;
    }

    public async Task<RoomResult> PhotoAsync(Partner partner, int? id, HubPhotoInput input, CancellationToken token)
    {
        var photos = db.GalleryPhotos.Where(row => row.PartnerId == partner.Id);
        var item = id.HasValue ? await photos.SingleOrDefaultAsync(row => row.Id == id, token) : new GalleryPhoto { PartnerId = partner.Id };
        if (item is null) return RoomResult.NotFound;
        if (input.Photo is { } file)
        {
            var upload = await StorePhotoAsync(file, token);
            if (upload.Url is null) return RoomResult.Invalid(upload.Error!);
            RetirePhoto(item.Url);
            item.Url = upload.Url;
        }
        item.Scene = Clean(input.Kind);
        if (item.Url is null && item.Scene is null) return RoomResult.Invalid("Choose a Gather scene or a photo.");
        item.Palette = Clean(input.Palette);
        item.Caption = input.Caption.Trim();
        if (!id.HasValue)
        {
            item.IsCover = !await photos.AnyAsync(row => row.IsCover, token);
            var max = await photos.MaxAsync(row => (short?)row.SortOrder, token) ?? -1;
            item.SortOrder = (short)Math.Min(max + 1, short.MaxValue);
            db.GalleryPhotos.Add(item);
        }
        return RoomResult.Ok;
    }

    public async Task<RoomResult> PhotoActionAsync(Partner partner, int id, bool cover, CancellationToken token)
    {
        var photos = db.GalleryPhotos.Where(row => row.PartnerId == partner.Id);
        var item = await photos.SingleOrDefaultAsync(row => row.Id == id, token);
        if (item is null) return RoomResult.NotFound;
        if (cover)
        {
            if (item.IsCover) return RoomResult.Ok;
            await photos.Where(row => row.IsCover).ExecuteUpdateAsync(set => set.SetProperty(row => row.IsCover, false), token);
            item.IsCover = true;
        }
        else
        {
            // Clear the cover before assigning its replacement so the filtered unique index never sees two.
            if (item.IsCover)
            {
                await photos.Where(row => row.Id == id).ExecuteUpdateAsync(set => set.SetProperty(row => row.IsCover, false), token);
                var replacement = await photos.Where(row => row.Id != id).OrderBy(row => row.SortOrder).ThenBy(row => row.Id).FirstOrDefaultAsync(token);
                if (replacement is not null) replacement.IsCover = true;
            }
            RetirePhoto(item.Url);
            db.GalleryPhotos.Remove(item);
        }
        return RoomResult.Ok;
    }

    public async Task<RoomResult> ReadNoticeAsync(Partner partner, int id, CancellationToken token)
    {
        var notice = await db.Notifications.SingleOrDefaultAsync(row => row.Id == id && row.PartnerId == partner.Id &&
            row.UserId == partner.OwnerId && row.Kind == "partner_notice", token);
        if (notice is null) return RoomResult.NotFound;
        notice.ReadAt ??= DateTime.UtcNow;
        return RoomResult.Ok;
    }

    internal async Task<(string? Url, string? Error)> StorePhotoAsync(IFormFile file, CancellationToken token)
    {
        if (file.Length is <= 0 or > PhotoLimit) return (null, "Choose a JPG, PNG or WebP photo up to 5 MB.");
        await using var source = file.OpenReadStream();
        var header = new byte[12];
        var length = await source.ReadAtLeastAsync(header, header.Length, false, token);
        var extension = PhotoExtension(header.AsSpan(0, length));
        if (extension is null) return (null, "Choose a valid JPG, PNG or WebP photo.");

        var key = Guid.NewGuid().ToString("N") + extension;
        var directory = Path.Combine(environment.WebRootPath, "uploads", "hub");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, key);
        newPhotos.Add(path);
        await using var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await destination.WriteAsync(header.AsMemory(0, length), token);
        await source.CopyToAsync(destination, token);
        return ("/uploads/hub/" + key, null);
    }

    internal void RetirePhoto(string? url)
    {
        const string prefix = "/uploads/hub/";
        if (url?.StartsWith(prefix, StringComparison.Ordinal) != true) return;
        var file = url[prefix.Length..];
        if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out _) ||
            Path.GetExtension(file) is not (".jpg" or ".png" or ".webp") || Path.GetFileName(file) != file)
            return;
        retiredPhotos.Add(Path.Combine(environment.WebRootPath, "uploads", "hub", file));
    }

    private static string? PhotoExtension(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(new byte[] { 0xff, 0xd8, 0xff })) return ".jpg";
        if (header.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a })) return ".png";
        return header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8) ? ".webp" : null;
    }

    private static string RequestStatus(string status) => status switch
    {
        "in_progress" => "In progress", "confirmed" => "Confirmed", "declined" => "Declined", _ => "New"
    };

    private static string Clock(TimeOnly? value) => value?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "";
    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static bool IsHttps(string? value) => Clean(value) is not { } text ||
        (Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0);
}