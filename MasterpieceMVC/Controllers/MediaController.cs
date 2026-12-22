using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Memories;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

[Authorize]
public class MediaController(GatherDbContext db, PhotoService photos, IWebHostEnvironment environment) : Controller
{
    private static readonly FileExtensionContentTypeProvider LegacyTypes = new();

    [HttpGet("/media/photos/{id:int}")]
    public async Task<IActionResult> Photo(int id, CancellationToken ct)
    {
        var userId = User.UserId();
        var admin = User.IsInRole(AppRoles.Admin) && await AccountRoles.IsActiveAdministratorAsync(db, userId, ct);
        var key = await db.Photos.AsNoTracking().Where(photo => photo.Id == id && (admin ||
            (photo.RemovedAt == null && (photo.AlbumId == null
                ? photo.UserId == userId || photo.User.Status == "active"
                : photo.Album!.Room.Stage == "done" && photo.Album.Room.RoomMembers.Any(member =>
                    member.UserId == userId && member.Status == "joined")))))
            .Select(photo => photo.Url).SingleOrDefaultAsync(ct);
        if (key is null) return NotFound();
        if (photos.Resolve(key) is { } stored) return PrivatePhoto(stored);

        // Older admin review fixtures point to a local image instead of an uploaded storage key.
        if (!admin || (!key.StartsWith("/assets/img/", StringComparison.Ordinal) && !key.StartsWith("/uploads/", StringComparison.Ordinal)) ||
            key.Split('/').Any(segment => segment is "." or "..") || key.Contains('\\') ||
            !LegacyTypes.TryGetContentType(key, out var type) || type is not ("image/jpeg" or "image/png" or "image/webp" or "image/gif"))
            return NotFound();
        var file = environment.WebRootFileProvider.GetFileInfo(key[1..]);
        if (!file.Exists || file.IsDirectory) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        return File(file.CreateReadStream(), type);
    }

    [HttpGet("/media/avatars/{userId:int}")]
    public async Task<IActionResult> Avatar(int userId, CancellationToken ct)
    {
        var viewerId = User.UserId();
        var admin = User.IsInRole(AppRoles.Admin) && await AccountRoles.IsActiveAdministratorAsync(db, viewerId, ct);
        if (!admin && !await CanViewAvatarAsync(db, viewerId, userId, ct)) return NotFound();
        var url = await db.Users.AsNoTracking().Where(user => user.Id == userId && (admin || user.Status == "active"))
            .Select(user => user.AvatarUrl).SingleOrDefaultAsync(ct);
        return photos.ResolveAvatar(userId, url) is { } avatar ? PrivatePhoto(avatar) : NotFound();
    }

    internal static Task<bool> CanViewAvatarAsync(GatherDbContext db, int viewerId, int ownerId, CancellationToken ct = default)
    {
        if (viewerId <= 0 || ownerId <= 0) return Task.FromResult(false);
        if (viewerId == ownerId) return Task.FromResult(true);

        var rooms = db.Rooms.AsNoTracking();
        var pending = RoomQueryService.PendingRooms(rooms, viewerId);
        var joined = rooms.Where(room => room.Moderation == "active" &&
            room.RoomMembers.Any(member => member.UserId == viewerId && member.Status == "joined"));
        return joined.Concat(pending).AnyAsync(room =>
            room.RoomMembers.Any(member => member.UserId == ownerId && member.Status == "joined"), ct);
    }

    private IActionResult PrivatePhoto(StoredPhoto photo)
    {
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(photo.Path, photo.ContentType);
    }
}
