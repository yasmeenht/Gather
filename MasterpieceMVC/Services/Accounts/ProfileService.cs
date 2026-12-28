using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Account;
using MasterpieceMVC.Services.Memories;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Accounts;

public sealed record ProfileDetails(string Name, string? User, string? Email, string? Bio, string? City, string? Avatar, int? CityId);
public sealed record ProfileSettings(bool PushEnabled, bool EmailMyTurn, bool ShowInSuggestions, bool WeeklyDigestOptIn);
public sealed record ProfilePlace(int Id, string Name, string Area, string K);
public sealed record ProfilePost(int Id, string Url, string? Cap, string? Loc, string Date, decimal? Ar, int Likes, bool Liked);
public sealed record ProfileData(ProfileDetails Profile, string[] Interests, ProfileSettings Settings,
    IReadOnlyList<ProfilePlace> SavedPlaces, IReadOnlyList<ProfilePost> Posts);
public sealed record ProfileTaggedPhoto(int Id, int RoomId, string Url, string? Cap, string? Loc, string Date,
    decimal? Ar, IReadOnlyList<string> People, int Likes, bool Liked);
public sealed record ProfileLike(bool Liked, int Count);
public sealed record ProfileCity(int Id, string Name);
public sealed record NavbarProfile(string Name, string? Avatar)
{
    public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Take(2).Select(part => part[0])).ToUpperInvariant();
}
public sealed record ProfileResult(int Status, string? Message = null);

public class ProfileService(GatherDbContext db, PhotoService photos)
{
    private static readonly JsonSerializerOptions InterestJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private Task<NavbarProfile?>? navbar;

    public Task<NavbarProfile?> NavbarAsync(int userId, CancellationToken ct) => navbar ??=
        db.Users.AsNoTracking().Where(user => user.Id == userId)
            .Select(user => new NavbarProfile(user.FullName, user.AvatarUrl)).SingleOrDefaultAsync(ct);

    public async Task<ProfileData?> GetAsync(int userId, CancellationToken ct)
    {
        var row = await db.Users.AsNoTracking().Where(user => user.Id == userId)
            .Select(user => new
            {
                Profile = new ProfileDetails(user.FullName, user.Handle, user.Email, user.Bio,
                    user.City == null ? null : user.City.Name, user.AvatarUrl, user.CityId),
                user.Interests,
                Settings = new ProfileSettings(user.PushEnabled, user.EmailMyTurn, user.ShowInSuggestions, user.WeeklyDigestOptIn)
            }).SingleOrDefaultAsync(ct);
        if (row is null) return null;

        var saved = await db.SavedPlaces.AsNoTracking().Where(item => item.UserId == userId && item.Place.Status == "live")
            .OrderByDescending(item => item.CreatedAt).ThenBy(item => item.PlaceId)
            .Select(item => new { item.PlaceId, item.Place.Name, item.Place.Area, item.Place.Category }).ToListAsync(ct);

        var posts = await OwnPosts(userId).AsNoTracking().Where(photo => photo.RemovedAt == null)
            .OrderByDescending(photo => photo.CreatedAt).ThenByDescending(photo => photo.Id)
            .Select(photo => new { photo.Id, photo.Caption, photo.Location, photo.CreatedAt, photo.AspectRatio,
                Likes = photo.PhotoLikes.Count, Liked = photo.PhotoLikes.Any(like => like.UserId == userId) }).ToListAsync(ct);

        return new(row.Profile, ReadInterests(row.Interests), row.Settings,
            saved.Select(place => new ProfilePlace(place.PlaceId, place.Name, place.Area, Art(place.Category))).ToArray(),
            posts.Select(photo => new ProfilePost(photo.Id, $"/media/photos/{photo.Id}", photo.Caption, photo.Location,
                photo.CreatedAt.ToString("d MMM yyyy", CultureInfo.InvariantCulture), photo.AspectRatio, photo.Likes, photo.Liked)).ToArray());
    }

    public async Task<IReadOnlyList<ProfileTaggedPhoto>> TaggedAsync(int userId, CancellationToken ct)
    {
        var rows = await db.PhotoTags.AsNoTracking().Where(tag => tag.UserId == userId &&
            tag.Photo.UserId != userId && tag.Photo.RemovedAt == null && tag.Photo.Album != null &&
            tag.Photo.Album.Room.Stage == "done" && tag.Photo.Album.Room.RoomMembers.Any(member =>
                member.UserId == userId && member.Status == "joined"))
            .OrderByDescending(tag => tag.Photo.CreatedAt).ThenByDescending(tag => tag.PhotoId)
            .Select(tag => new
            {
                tag.PhotoId, tag.Photo.Album!.RoomId, tag.Photo.Caption, tag.Photo.Location, tag.Photo.CreatedAt,
                tag.Photo.AspectRatio, Names = tag.Photo.PhotoTags.OrderBy(person => person.UserId)
                    .Select(person => person.User.FullName).ToList(),
                Likes = tag.Photo.PhotoLikes.Count, Liked = tag.Photo.PhotoLikes.Any(like => like.UserId == userId)
            }).ToListAsync(ct);
        return rows.Select(photo => new ProfileTaggedPhoto(photo.PhotoId, photo.RoomId, $"/media/photos/{photo.PhotoId}",
            photo.Caption, photo.Location, photo.CreatedAt.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
            photo.AspectRatio, photo.Names, photo.Likes, photo.Liked)).ToArray();
    }

    public async Task<ProfileLike?> SetPostLikeAsync(int userId, int id, bool liked, CancellationToken ct)
    {
        if (!await OwnPosts(userId).AnyAsync(photo => photo.Id == id && photo.RemovedAt == null, ct)) return null;
        var likes = db.PhotoLikes.Where(like => like.PhotoId == id);
        var mine = likes.Where(like => like.UserId == userId);
        if (!liked)
            await mine.ExecuteDeleteAsync(ct);
        else if (!await mine.AnyAsync(ct))
        {
            db.PhotoLikes.Add(new PhotoLike { PhotoId = id, UserId = userId });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (Unique(ex)) { }
        }
        return new(liked, await likes.CountAsync(ct));
    }

    public Task<List<ProfileCity>> CitiesAsync(CancellationToken ct) =>
        db.Cities.AsNoTracking().OrderBy(city => city.Name).Select(city => new ProfileCity(city.Id, city.Name)).ToListAsync(ct);

    public async Task<List<ProfilePlace>> FindPlacesAsync(string? q, CancellationToken ct)
    {
        var live = db.Places.AsNoTracking().Where(place => place.Status == "live");
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            live = live.Where(place => place.Name.Contains(term) || place.Area.Contains(term));
        }
        var rows = await live.OrderBy(place => place.Name).ThenBy(place => place.Id).Take(50)
            .Select(place => new { place.Id, place.Name, place.Area, place.Category }).ToListAsync(ct);
        return rows.Select(place => new ProfilePlace(place.Id, place.Name, place.Area, Art(place.Category))).ToList();
    }

    public async Task<ProfileResult> EditAsync(int userId, EditProfileViewModel input, CancellationToken ct)
    {
        var name = input.FullName.Trim();
        if (name.Length < 2) return new(400, "Enter a name between 2 and 100 characters.");
        if (input.CityId is { } cityId && !await db.Cities.AnyAsync(city => city.Id == cityId, ct))
            return new(400, "Choose a valid city.");

        var interests = (input.Interests ?? "").Split(',').Select(Clean).OfType<string>().Distinct().ToArray();
        if (interests.Length > 10 || interests.Any(item => item.Length > 40))
            return new(400, "Enter up to 10 interests of 40 characters each.");
        var interestsJson = interests.Length == 0 ? null : JsonSerializer.Serialize(interests, InterestJson);
        if (interestsJson?.Length > 600) return new(400, "These interests are too long to save together.");

        var bio = Clean(input.Bio)?.ReplaceLineEndings("\n");
        if (bio?.Length > 160) return new(400, "Your bio can be at most 160 characters.");
        var handle = Clean(input.Handle);
        if (handle is not null && await db.Users.AnyAsync(user => user.Id != userId && user.Handle == handle, ct))
            return new(400, "That username is taken.");

        var user = await db.Users.FindAsync([userId], ct);
        if (user is null) return new(404);
        user.FullName = name;
        user.Handle = handle;
        user.CityId = input.CityId;
        user.Bio = bio;
        user.Interests = interestsJson;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (Unique(ex) && ex.InnerException!.Message.Contains("UQ_users_handle", StringComparison.OrdinalIgnoreCase))
        {
            return new(400, "That username is taken.");
        }
        return new(204);
    }

    /// <summary>Turns one switch of the Settings tab on or off.</summary>
    public const int MostPins = 6;

    public async Task<HashSet<int>> PinnedAsync(int userId, CancellationToken token) =>
        (await db.RoomMembers.AsNoTracking().Where(row => row.UserId == userId && row.Status == "joined" && row.PinnedAt != null).Select(row => row.RoomId).ToListAsync(token)).ToHashSet();

    /// <summary>Only a finished Gather this person took part in can be pinned.</summary>
    public async Task<ProfileResult> PinAsync(int userId, int roomId, bool on, CancellationToken token)
    {
        var member = await db.RoomMembers.SingleOrDefaultAsync(row => row.RoomId == roomId && row.UserId == userId && row.Status == "joined" && row.Room.Stage == "done", token);
        if (member is null) return new ProfileResult(StatusCodes.Status404NotFound);
        if (on && member.PinnedAt is null && await db.RoomMembers.CountAsync(row => row.UserId == userId && row.Status == "joined" && row.PinnedAt != null, token) >= MostPins)
            return new ProfileResult(StatusCodes.Status400BadRequest, $"You can pin up to {MostPins} Gathers. Unpin one first.");
        member.PinnedAt = on ? member.PinnedAt ?? DateTime.UtcNow : null;
        await db.SaveChangesAsync(token);
        return new ProfileResult(StatusCodes.Status204NoContent);
    }

    public async Task<ProfileResult> SetSettingAsync(int userId, string setting, bool on, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([userId], ct);
        if (user is null) return new(404);
        switch (setting)
        {
            case "push": user.PushEnabled = on; break;
            case "myTurn": user.EmailMyTurn = on; break;
            case "digest": user.WeeklyDigestOptIn = on; break;
            case "suggestions": user.ShowInSuggestions = on; break;
            default: return new(400, "Choose a setting.");
        }
        await db.SaveChangesAsync(ct);
        return new(204);
    }

    public async Task<(ProfileResult Result, string? Url)> UploadAvatarAsync(int userId, IFormFile? file, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Where(row => row.Id == userId)
            .Select(row => new { row.AvatarUrl }).SingleOrDefaultAsync(ct);
        if (user is null) return (new(404), null);
        var version = DateTime.UtcNow.Ticks;
        var upload = await photos.StoreAvatarAsync(file, userId, version, ct);
        if (upload.Photo is null) return (new(400, upload.Error), null);
        var url = $"/media/avatars/{userId}?v={version}";
        var saved = false;
        try
        {
            saved = await db.Users.Where(row => row.Id == userId && row.AvatarUrl == user.AvatarUrl)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.AvatarUrl, url), ct) == 1;
        }
        finally
        {
            if (!saved) photos.Delete(upload.Photo);
        }
        if (!saved) return (new(409, "Your avatar changed. Try again."), null);
        photos.Delete(photos.ResolveAvatar(userId, user.AvatarUrl));
        return (new(200), url);
    }

    public async Task<ProfileResult> DeleteAvatarAsync(int userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Where(row => row.Id == userId)
            .Select(row => new { row.AvatarUrl }).SingleOrDefaultAsync(ct);
        if (user is null) return new(404);
        if (user.AvatarUrl is null) return new(204);
        var changed = await db.Users.Where(row => row.Id == userId && row.AvatarUrl == user.AvatarUrl)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.AvatarUrl, (string?)null), ct);
        if (changed != 1) return new(409, "Your avatar changed. Try again.");
        photos.Delete(photos.ResolveAvatar(userId, user.AvatarUrl));
        return new(204);
    }

    public async Task<ProfileResult> SavePlaceAsync(int userId, int placeId, CancellationToken ct)
    {
        if (!await db.Places.AnyAsync(place => place.Id == placeId && place.Status == "live", ct)) return new(404);
        if (await db.SavedPlaces.AnyAsync(item => item.UserId == userId && item.PlaceId == placeId, ct)) return new(204);
        db.SavedPlaces.Add(new SavedPlace { UserId = userId, PlaceId = placeId });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (Unique(ex)) { return new(204); }
        return new(204);
    }

    public async Task RemovePlaceAsync(int userId, int placeId, CancellationToken ct) =>
        _ = await db.SavedPlaces.Where(item => item.UserId == userId && item.PlaceId == placeId).ExecuteDeleteAsync(ct);

    public async Task<ProfileResult> AddPostAsync(int userId, ProfilePhotoInput input, CancellationToken ct)
    {
        var upload = await photos.StoreAsync(input.File, null, ct);
        if (upload.Photo is null) return new(400, upload.Error);
        var stored = upload.Photo;
        db.Photos.Add(new Photo { UserId = userId, Url = stored.Key, Caption = Clean(input.Caption), Location = Clean(input.Location) });
        try { await db.SaveChangesAsync(ct); }
        catch { photos.Delete(stored); throw; }
        return new(204);
    }

    public async Task<ProfileResult> DeletePostAsync(int userId, int id, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var updated = await OwnPosts(userId).Where(photo => photo.Id == id && photo.RemovedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(photo => photo.RemovedAt, now), ct);
        return new(updated == 1 ? 204 : 404);
    }

    public async Task<ProfileResult> UpdateCaptionAsync(int userId, int id, string? caption, CancellationToken ct)
    {
        var updated = await OwnPosts(userId).Where(photo => photo.Id == id && photo.RemovedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(photo => photo.Caption, Clean(caption)), ct);
        return new(updated == 1 ? 204 : 404);
    }

    private IQueryable<Photo> OwnPosts(int userId) => db.Photos.Where(photo => photo.UserId == userId && photo.AlbumId == null);
    private static bool Unique(DbUpdateException ex) => ex.InnerException is SqlException { Number: 2601 or 2627 };
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string[] ReadInterests(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<string[]>(json)?.Where(value => !string.IsNullOrWhiteSpace(value)).ToArray() ?? []; }
        catch (JsonException) { return []; }
    }

    private static string Art(string category)
    {
        var value = category.ToLowerInvariant();
        if (value.Contains("coast") || value.Contains("sea") || value.Contains("spring")) return "deadsea";
        if (value.Contains("heritage") || value.Contains("archaeolog") || value.Contains("historic") || value.Contains("castle")) return "castle";
        if (value.Contains("restaurant") || value.Contains("caf") || value.Contains("food")) return "terrace";
        return "hike1";
    }
}
