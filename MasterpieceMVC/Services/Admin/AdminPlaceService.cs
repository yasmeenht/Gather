using MasterpieceMVC.Services.Accounts;
using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Admin;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Admin;

public sealed record AdminPlaceRow(int Id, string Name, string Category, string Area, string Price, string Status, string? Photo,
    string Kind, int? CityId, decimal? PriceFrom, string? Website, string? Reservation, string? Notes, string? TownSection, decimal MandatoryFeePerPerson,
    TimeOnly? OpensAt = null, TimeOnly? ClosesAt = null, byte ClosedWeekdays = 0);
public sealed record AdminPlaceCity(int Id, string Name);

public class AdminPlaceService(GatherDbContext db)
{
    public async Task<AdminPage<AdminPlaceRow>> ListAsync(string? q, string? status, int page, int size, CancellationToken ct)
    {
        var places = db.Places.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            places = places.Where(p => p.Name.Contains(term) || p.Area.Contains(term) || p.Category.Contains(term));
        }

        var filter = status?.Trim().ToLowerInvariant();
        if (filter is "live" or "review" or "hidden") places = places.Where(p => p.Status == filter);
        var paging = await AdminPaging.CountAsync(places, page, size, ct);
        var rows = await ReadAsync(places.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id)
            .Skip((paging.Page - 1) * paging.Size).Take(paging.Size), ct);
        return new(paging.Total, paging.Page, paging.Size, rows);
    }

    public async Task<AdminPlaceRow?> FindAsync(int id, CancellationToken ct) =>
        (await ReadAsync(db.Places.AsNoTracking().Where(p => p.Id == id), ct)).SingleOrDefault();

    private static async Task<List<AdminPlaceRow>> ReadAsync(IQueryable<Place> places, CancellationToken ct)
    {
        var rows = await places.Select(p => new
        {
            p.Id, p.Name, p.Category, p.Area, p.PriceFrom, p.PriceLabel, p.Status, p.Kind, p.CityId,
            p.WebsiteUrl, p.ReservationUrl, p.Notes, p.TownSection, p.MandatoryFeePerPerson,
            p.OpensAt, p.ClosesAt, p.ClosedWeekdays,
            Photo = p.GalleryPhotos.OrderByDescending(g => g.IsCover).ThenBy(g => g.SortOrder)
                .Select(g => g.Url).FirstOrDefault()
        }).ToListAsync(ct);
        return rows.Select(p => new AdminPlaceRow(
            p.Id, p.Name, p.Category, p.Area, p.PriceLabel ?? PriceLabel(p.PriceFrom) ?? "—",
            AdminPaging.Label(p.Status), p.Photo, p.Kind, p.CityId, p.PriceFrom, p.WebsiteUrl,
            p.ReservationUrl, p.Notes, p.TownSection, p.MandatoryFeePerPerson, p.OpensAt, p.ClosesAt, p.ClosedWeekdays)).ToList();
    }

    public Task<List<AdminPlaceCity>> CitiesAsync(CancellationToken ct) =>
        db.Cities.AsNoTracking().OrderBy(city => city.Name).Select(city => new AdminPlaceCity(city.Id, city.Name)).ToListAsync(ct);

    public async Task<AdminDecision> SaveAsync(int? id, int actor, PlaceInput input, CancellationToken ct)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, actor, ct)) return new(403);
        if (!AdminUrls.IsHttp(input.Website) || !AdminUrls.IsHttp(input.Reservation))
            return new(400, "Use an http or https link.");
        if (input.OpensAt.HasValue != input.ClosesAt.HasValue || input.OpensAt >= input.ClosesAt)
            return new(400, "Enter both hours, with the closing time after the opening time, or leave both empty.");
        var closed = input.ClosedOn is { Length: > 0 } ? Weekdays.Pack(input.ClosedOn) : 0;
        if (closed is null or Weekdays.All) return new(400, "Choose the days it is closed. A place that is always closed should be hidden.");
        if (input.CityId is { } city && !await db.Cities.AnyAsync(c => c.Id == city, ct))
            return new(400, "Choose a valid city.");

        var place = id is { } placeId ? await db.Places.FindAsync([placeId], ct) : new Place { AddedBy = actor };
        if (place is null) return new(404);
        if (input.PriceFrom == 0 && input.ConfirmFreeEntry != true && (id is null || place.PriceFrom != 0))
            return new(400, "Confirm that entry is free before saving a zero price.");
        if (id is null && await db.Places.AnyAsync(p => p.Name == input.Name.Trim() && p.Kind == input.Kind && p.CityId == input.CityId, ct))
            return new(400, "This place is already in the list. Open it to change it.");
        if (id is null)
        {
            var review = await db.SiteSettings.Where(s => s.SettingsId == 1).Select(s => s.ReviewNewPlaces).SingleAsync(ct);
            place.Status = review ? "review" : "live";
            db.Places.Add(place);
        }
        place.Name = input.Name.Trim();
        place.Kind = input.Kind;
        place.Category = input.Category.Trim();
        place.CityId = input.CityId;
        place.Area = input.Area.Trim();
        if (input.PriceFrom == 0 && input.ConfirmFreeEntry == true)
            place.PriceLabel = "Free entry";
        else if (id is null || place.PriceFrom != input.PriceFrom) place.PriceLabel = PriceLabel(input.PriceFrom);
        place.PriceFrom = input.PriceFrom;
        if (input.MandatoryFeePerPerson is decimal fee) place.MandatoryFeePerPerson = fee;
        (place.OpensAt, place.ClosesAt, place.ClosedWeekdays) = (input.OpensAt, input.ClosesAt, closed.Value);
        place.WebsiteUrl = AdminUrls.Optional(input.Website);
        place.ReservationUrl = AdminUrls.Optional(input.Reservation);
        place.Notes = AdminUrls.Optional(input.Notes);
        place.TownSection = AdminUrls.Optional(input.TownSection);
        await db.SaveChangesAsync(ct);
        return new(204);
    }

    public async Task<AdminDecision> StatusAsync(int id, string? status, int actor, CancellationToken ct)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, actor, ct)) return new(403);
        if (status is not ("live" or "hidden" or "review")) return new(400, "Choose Live, Hidden, or Review.");
        var updated = await db.Places.Where(p => p.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, status), ct);
        return new(updated == 0 ? 404 : 204);
    }

    private static string? PriceLabel(decimal? price) => price is { } value
        ? value.ToString("0.##", CultureInfo.InvariantCulture) + " JD" : null;
}

internal static class AdminUrls
{
    internal static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>The address when it is an ordinary web link, otherwise null.</summary>
    internal static string? Link(string? value) => Optional(value) is { } link && IsHttp(link) ? link : null;

    internal static bool IsHttp(string? value) => string.IsNullOrWhiteSpace(value) ||
        (Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && !string.IsNullOrEmpty(uri.Host));
}
