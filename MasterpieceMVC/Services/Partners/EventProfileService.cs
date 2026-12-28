using System.Linq.Expressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Events;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

public sealed record EventPhotoDto(int Id, string? Url, string? Kind, string? Palette, string? Caption);
public sealed record EventPackageDto(int Id, string Title, string Included, decimal Price, short SortOrder,
    bool IsHidden, IReadOnlyList<EventPhotoDto> Photos);
public sealed record PastEventDto(int Id, string Title, DateOnly HeldOn, string Description, IReadOnlyList<EventPhotoDto> Photos);
public sealed record EventFeatureDto(int Id, string Name, decimal Price, string Unit, bool IsHidden, string Category = "other", string? Description = null,
    string? ImageUrl = null, int? Available = null, bool AlwaysIncluded = false);
public sealed record EventSectionsDto(IReadOnlyList<EventPackageDto> Packages, IReadOnlyList<PastEventDto> PastEvents,
    IReadOnlyList<EventFeatureDto> Features)
{
    public static readonly EventSectionsDto Empty = new([], [], []);
}
public sealed record EventOrganizerCard(int Id, string Name, string Area, short? Max, string[] Occasions, string[] Cities);
public sealed record PublicEventAbout(int Id, string Name, string? Tagline, string? Description, string Email, string Phone,
    string? Whatsapp, string City, string? Area, string? StreetAddress, string? MapLocation, decimal? Latitude, decimal? Longitude);
public sealed record PublicEventProfile(PublicEventAbout About, EventSectionsDto Sections);

public enum EventPhotoOwner { Package, PastEvent }

public sealed class EventProfileService(GatherDbContext db)
{
    private static readonly Expression<Func<GalleryPhoto, EventPhotoDto>> Photo =
        row => new EventPhotoDto(row.Id, row.Url, row.Scene, row.Palette, row.Caption);

    public async Task<EventSectionsDto> SectionsAsync(int partnerId, bool includeHidden, CancellationToken token)
    {
        var packages = await db.EventPackages.AsNoTracking().Where(row => row.PartnerId == partnerId && (includeHidden || !row.IsHidden))
            .OrderBy(row => row.SortOrder).ThenBy(row => row.Title).ThenBy(row => row.Id)
            .Select(row => new EventPackageDto(row.Id, row.Title, row.Included, row.Price, row.SortOrder, row.IsHidden,
                row.GalleryPhotos.AsQueryable().OrderBy(photo => photo.SortOrder).ThenBy(photo => photo.Id).Select(Photo).ToList()))
            .ToListAsync(token);
        var pastEvents = await db.PartnerEvents.AsNoTracking().Where(row => row.PartnerId == partnerId)
            .OrderByDescending(row => row.HeldOn).ThenByDescending(row => row.Id)
            .Select(row => new PastEventDto(row.Id, row.Title, row.HeldOn, row.Description,
                row.GalleryPhotos.AsQueryable().OrderBy(photo => photo.SortOrder).ThenBy(photo => photo.Id).Select(Photo).ToList()))
            .ToListAsync(token);
        var features = await db.EventFeatures.AsNoTracking().Where(row => row.PartnerId == partnerId && (includeHidden || !row.IsHidden))
            .OrderBy(row => row.Name).ThenBy(row => row.Id)
            .Select(row => new EventFeatureDto(row.Id, row.Name, row.Price, row.Unit, row.IsHidden, row.Category, row.Description, row.ImageUrl, row.Available, row.AlwaysIncluded)).ToListAsync(token);
        return new(packages, pastEvents, features);
    }

    public async Task<IReadOnlyList<EventOrganizerCard>> DirectoryAsync(CancellationToken token)
    {
        var cities = await db.Cities.AsNoTracking().ToDictionaryAsync(row => row.Id, row => row.Name, token);
        var rows = await VisibleOrganizers().OrderBy(row => row.Name).ThenBy(row => row.Id)
            .Select(row => new
            {
                row.Id, row.Name, row.CityId, row.ServiceCityIdsJson, row.MaxGroup,
                Occasions = db.PartnerTags.Where(link => link.PartnerId == row.Id && link.Tag.Kind == "occasion").OrderBy(link => link.Tag.Name).Select(link => link.Tag.Name).ToArray()
            }).ToListAsync(token);
        // The same cities as in an event request, so the directory never shows an organiser who would not get the request.
        return rows.Select(row =>
        {
            var served = EventCoverage.Cities(row.CityId, row.ServiceCityIdsJson).Where(cities.ContainsKey).Select(id => cities[id]).Order().ToArray();
            var area = served.Length == 0 ? "No city chosen yet" : served.Length <= 3 ? string.Join(", ", served) : $"{string.Join(", ", served.Take(3))} and {served.Length - 3} more";
            return new EventOrganizerCard(row.Id, row.Name, area, row.MaxGroup, row.Occasions, served);
        }).ToList();
    }

    public async Task<PublicEventProfile?> PublicAsync(int partnerId, CancellationToken token)
    {
        var about = await VisibleOrganizers().Where(row => row.Id == partnerId)
            .Select(row => new PublicEventAbout(row.Id, row.Name, row.Tagline, row.Description, row.Email, row.Phone,
                row.Whatsapp, row.City.Name, row.Area, row.StreetAddress, row.MapUrl, row.Latitude, row.Longitude))
            .SingleOrDefaultAsync(token);
        return about is null ? null : new(about, await SectionsAsync(partnerId, false, token));
    }

    private IQueryable<Partner> VisibleOrganizers() =>
        PartnerVisibility.PublicDirectory(db.Partners.AsNoTracking(), PartnerVisibility.AmmanToday())
            .Where(row => row.PartnerType == "events");

    public async Task<RoomResult> PackageAsync(int partnerId, int? id, EventPackageInput input, CancellationToken token)
    {
        var row = id.HasValue
            ? await db.EventPackages.SingleOrDefaultAsync(row => row.Id == id && row.PartnerId == partnerId, token)
            : new EventPackage { PartnerId = partnerId };
        if (row is null) return RoomResult.NotFound;
        row.Title = input.Title.Trim();
        row.Included = input.Included.Trim();
        row.Price = input.Price;
        row.SortOrder = input.SortOrder;
        if (!id.HasValue) db.EventPackages.Add(row);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> PackageVisibilityAsync(int partnerId, int id, bool hidden, CancellationToken token)
    {
        var row = await db.EventPackages.SingleOrDefaultAsync(row => row.Id == id && row.PartnerId == partnerId, token);
        if (row is null) return RoomResult.NotFound;
        // A package keeps its ID and details for future references from requests.
        row.IsHidden = hidden;
        return RoomResult.Ok;
    }

    public async Task<RoomResult> PastEventAsync(int partnerId, int? id, PartnerEventInput input, CancellationToken token)
    {
        var row = id.HasValue
            ? await db.PartnerEvents.SingleOrDefaultAsync(row => row.Id == id && row.PartnerId == partnerId, token)
            : new PartnerEvent { PartnerId = partnerId };
        if (row is null) return RoomResult.NotFound;
        if (input.HeldOn == default || input.HeldOn > PartnerVisibility.AmmanToday())
            return RoomResult.Invalid("Choose a date when the event has already taken place.");
        row.Title = input.Title.Trim();
        row.HeldOn = input.HeldOn;
        row.Description = input.Description.Trim();
        if (!id.HasValue) db.PartnerEvents.Add(row);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> RemovePastEventAsync(int partnerId, int id, Action<string?> retire, CancellationToken token)
    {
        var row = await db.PartnerEvents.Include(row => row.GalleryPhotos)
            .SingleOrDefaultAsync(row => row.Id == id && row.PartnerId == partnerId, token);
        if (row is null) return RoomResult.NotFound;
        foreach (var photo in row.GalleryPhotos) retire(photo.Url);
        db.GalleryPhotos.RemoveRange(row.GalleryPhotos);
        db.PartnerEvents.Remove(row);
        return RoomResult.Ok;
    }

    /// <summary>Saves one item of the catalogue. Versions that were already sent keep their own name and price.</summary>
    public async Task<RoomResult> FeatureAsync(int partnerId, int? id, EventFeatureInput input,
        Func<IFormFile, CancellationToken, Task<(string? Url, string? Error)>> uploadPhoto, Action<string?> retire, CancellationToken token)
    {
        var row = id.HasValue
            ? await db.EventFeatures.SingleOrDefaultAsync(row => row.Id == id && row.PartnerId == partnerId, token)
            : new EventFeature { PartnerId = partnerId };
        if (row is null) return RoomResult.NotFound;
        if (!EventCatalog.IsUnit(input.Unit)) return RoomResult.Invalid("Choose how this item is priced.");
        if (EventCatalog.Categories.All(category => category.Id != input.Category)) return RoomResult.Invalid("Choose a category.");
        if (input.Photo is { } file)
        {
            var upload = await uploadPhoto(file, token);
            if (upload.Url is null) return RoomResult.Invalid(upload.Error!);
            retire(row.ImageUrl);
            row.ImageUrl = upload.Url;
        }
        else if (input.RemovePhoto)
        {
            retire(row.ImageUrl);
            row.ImageUrl = null;
        }
        row.Name = input.Name.Trim();
        row.Category = input.Category;
        row.Description = HubService.Clean(input.Description);
        row.Price = input.Price;
        row.Unit = input.Unit;
        row.Available = input.Available;
        row.AlwaysIncluded = input.AlwaysIncluded;
        if (!id.HasValue) db.EventFeatures.Add(row);
        return RoomResult.Ok;
    }

    public async Task<EventSettings> RulesAsync(int partnerId, CancellationToken token) =>
        await db.EventSettings.AsNoTracking().SingleOrDefaultAsync(row => row.PartnerId == partnerId, token) ?? new EventSettings { PartnerId = partnerId };

    public async Task<RoomResult> SaveRulesAsync(int partnerId, EventRulesInput input, CancellationToken token)
    {
        var row = await db.EventSettings.SingleOrDefaultAsync(row => row.PartnerId == partnerId, token);
        if (row is null) db.EventSettings.Add(row = new EventSettings { PartnerId = partnerId });
        row.EventsPerDay = input.EventsPerDay;
        row.OfferDays = input.OfferDays;
        row.MinimumOrder = input.MinimumOrder;
        row.CancellationPolicy = HubService.Clean(input.CancellationPolicy);
        var partner = await db.Partners.SingleAsync(row => row.Id == partnerId, token);
        partner.MaxGroup = input.MaxGuests;
        if (partner.MinGroup > input.MaxGuests) partner.MinGroup = null;
        return RoomResult.Ok;
    }

    public async Task<RoomResult> FeatureVisibilityAsync(int partnerId, int id, bool hidden, CancellationToken token)
    {
        var row = await db.EventFeatures.SingleOrDefaultAsync(row => row.Id == id && row.PartnerId == partnerId, token);
        if (row is null) return RoomResult.NotFound;
        row.IsHidden = hidden;
        return RoomResult.Ok;
    }

    public async Task<RoomResult> PhotoAsync(int partnerId, EventPhotoOwner owner, int id, int? photoId, HubPhotoInput input,
        Func<IFormFile, CancellationToken, Task<(string? Url, string? Error)>> uploadPhoto,
        Action<string?> retire, CancellationToken token)
    {
        if (!await OwnsPhotoParentAsync(partnerId, owner, id, token)) return RoomResult.NotFound;
        var photos = PhotosFor(owner, id);
        var row = photoId.HasValue
            ? await photos.SingleOrDefaultAsync(row => row.Id == photoId, token)
            : new GalleryPhoto
            {
                EventPackageId = owner == EventPhotoOwner.Package ? id : null,
                PartnerEventId = owner == EventPhotoOwner.PastEvent ? id : null
            };
        if (row is null) return RoomResult.NotFound;
        if (input.Photo is { } file)
        {
            var upload = await uploadPhoto(file, token);
            if (upload.Url is null) return RoomResult.Invalid(upload.Error!);
            retire(row.Url);
            row.Url = upload.Url;
        }
        row.Scene = HubService.Clean(input.Kind);
        row.Palette = HubService.Clean(input.Palette);
        if (row.Url is null && row.Scene is null) return RoomResult.Invalid("Choose a Gather scene or upload a photo.");
        row.Caption = input.Caption.Trim();
        if (!photoId.HasValue)
        {
            var last = await photos.MaxAsync(row => (short?)row.SortOrder, token) ?? -1;
            row.SortOrder = (short)Math.Min(short.MaxValue, last + 1);
            db.GalleryPhotos.Add(row);
        }
        return RoomResult.Ok;
    }

    public async Task<RoomResult> RemovePhotoAsync(int partnerId, EventPhotoOwner owner, int id, int photoId,
        Action<string?> retire, CancellationToken token)
    {
        if (!await OwnsPhotoParentAsync(partnerId, owner, id, token)) return RoomResult.NotFound;
        var row = await PhotosFor(owner, id).SingleOrDefaultAsync(photo => photo.Id == photoId, token);
        if (row is null) return RoomResult.NotFound;
        retire(row.Url);
        db.GalleryPhotos.Remove(row);
        return RoomResult.Ok;
    }

    private Task<bool> OwnsPhotoParentAsync(int partnerId, EventPhotoOwner owner, int id, CancellationToken token) =>
        owner == EventPhotoOwner.Package
            ? db.EventPackages.AnyAsync(row => row.Id == id && row.PartnerId == partnerId, token)
            : db.PartnerEvents.AnyAsync(row => row.Id == id && row.PartnerId == partnerId, token);

    private IQueryable<GalleryPhoto> PhotosFor(EventPhotoOwner owner, int id) => owner == EventPhotoOwner.Package
        ? db.GalleryPhotos.Where(row => row.EventPackageId == id)
        : db.GalleryPhotos.Where(row => row.PartnerEventId == id);
}