using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Memories;
using MasterpieceMVC.Services.Admin;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Memories;

public sealed record GalleryDecorations(bool Tape, bool Pins, bool Doodles, bool Extras);
public sealed record GalleryStyle(string Theme, string Layout, string Bg, string Acc, string Tex, string Frame, GalleryDecorations Deco);
public sealed record GalleryPhotoRow(int Id, string Url, string? Cap, string? Loc, string[] People, string Lay,
    decimal? Ar, int Likes, bool LikedByMe, bool Mine, string Size, string Look, short Rotation, short SortOrder, int[] TagIds);
public sealed record GalleryAlbumRow(int Id, int RoomId, string Name, string Type, string Place, string Location, string Date,
    string Mon, string Ph, string[] Members, string? Note, GalleryPhotoRow[] Photos, GalleryStyle Cfg, bool ReadOnly);
public sealed record GalleryResult(int Status, string? Message = null, int? NewId = null);

public class AlbumService(GatherDbContext db, PhotoService storage, SiteSettingsService settings)
{
    private sealed record Access(int Id, int RoomId, string Moderation);
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");

    private IQueryable<Album> Joined(int userId) => db.Albums.Where(a => a.Room.Stage == "done" &&
        a.Room.RoomMembers.Any(m => m.UserId == userId && m.Status == "joined"));

    public Task<bool> CanViewAsync(int userId, int id, bool byRoom, CancellationToken ct) =>
        Joined(userId).AnyAsync(album => byRoom ? album.RoomId == id : album.Id == id, ct);

    public async Task<IReadOnlyList<GalleryAlbumRow>> ListAsync(int userId, int? id, CancellationToken ct)
    {
        var albums = Joined(userId).AsNoTracking();
        if (id is { } albumId) albums = albums.Where(a => a.Id == albumId);
        var rows = await albums.OrderByDescending(a => a.Room.CompletedAt).ThenByDescending(a => a.Id).AsSplitQuery()
            .Select(a => new
            {
                a.Id, a.RoomId, a.Title, a.Room.GatherType, a.Room.Area, a.Room.Name, a.Room.CompletedAt, a.CreatedAt, a.Room.StartDate,
                a.StickyNote, a.Theme, a.Layout, a.Background, a.Accent, a.Texture, a.Frame, a.ShowTape, a.ShowPins,
                a.ShowDoodles, a.ShowExtras, a.Room.Moderation,
                Plan = a.Room.Recommendations.Where(p => p.IsFinal).OrderBy(p => p.Id).Select(p => new { p.Title, p.Area, p.PlannedDate }).FirstOrDefault(),
                Members = a.Room.RoomMembers.Where(m => m.Status == "joined" && m.UserId != null).OrderBy(m => m.Id)
                    .Select(m => m.UserId!.Value).ToArray(),
                Photos = a.Photos.Where(p => p.RemovedAt == null).OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
                    .Select(p => new
                    {
                        p.Id, p.Caption, p.Location, p.AspectRatio, Likes = p.PhotoLikes.Count,
                        Liked = p.PhotoLikes.Any(l => l.UserId == userId), Mine = p.UserId == userId,
                        p.Size, p.Look, p.Rotation, p.SortOrder,
                        Tags = p.PhotoTags.Where(t => a.Room.RoomMembers.Any(m => m.UserId == t.UserId && m.Status == "joined"))
                            .OrderBy(t => t.UserId).Select(t => new { t.UserId, t.User.FullName }).ToArray()
                    }).ToArray()
            }).ToListAsync(ct);
        return rows.Select(a =>
        {
            // The day it happened, not the day somebody pressed "completed".
            var date = a.Plan?.PlannedDate ?? (a.GatherType == "other" ? a.StartDate
                : DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(a.CompletedAt ?? a.CreatedAt, DateTimeKind.Utc), Amman)));
            var photos = a.Photos.Select(p => new GalleryPhotoRow(p.Id, $"/media/photos/{p.Id}", p.Caption, p.Location,
                p.Tags.Select(t => t.FullName).ToArray(), p.AspectRatio is > 1.2m ? "ls" : p.AspectRatio is < .9m ? "p" : "t",
                p.AspectRatio, p.Likes, p.Liked, p.Mine, p.Size, p.Look, p.Rotation, p.SortOrder, p.Tags.Select(t => t.UserId).ToArray())).ToArray();
            var cover = a.GatherType switch { "restaurant" => "terrace", "tourism" => "castle", "activity" => "hike1", _ => "friends1" };
            return (Day: date, Album: new GalleryAlbumRow(a.Id, a.RoomId, a.Title, a.GatherType, a.Plan?.Title ?? a.Name, a.Plan?.Area ?? a.Area ?? "",
                date.ToString("d MMM yyyy", En), date.ToString("MMM yyyy", En), cover,
                a.Members.Select(m => m == userId ? "me" : $"u{m}").ToArray(), a.StickyNote, photos,
                new(a.Theme, a.Layout, a.Background, a.Accent, a.Texture, a.Frame,
                    new(a.ShowTape, a.ShowPins, a.ShowDoodles, a.ShowExtras)), a.Moderation != "active"));
        }).OrderByDescending(row => row.Day).Select(row => row.Album).ToArray();
    }

    public Task<GalleryResult> UploadAsync(int userId, int albumId, AlbumUpload input, CancellationToken ct) =>
        AddAsync(userId, albumId, input, null, ct);

    public Task<GalleryResult> ShareAsync(int userId, int albumId, SharePhotoInput input, CancellationToken ct) =>
        AddAsync(userId, albumId, null, input.SourcePhotoId, ct);

    private async Task<GalleryResult> AddAsync(int userId, int albumId, AlbumUpload? input, int? sourceId, CancellationToken ct)
    {
        StoredPhoto? stored = null;
        var committed = false;
        try
        {
            var result = await WriteAsync(userId, albumId, async access =>
            {
                if (!(await settings.GetAsync(ct)).Galleries) return new(400, "Shared gallery uploads are disabled.");
                var photo = new Photo { AlbumId = albumId, UserId = userId };
                if (sourceId is { } source)
                {
                    var post = await db.Photos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == source && p.UserId == userId &&
                        p.AlbumId == null && p.RemovedAt == null, ct);
                    if (post is null) return new(404);
                    if (await db.Photos.AnyAsync(p => p.AlbumId == albumId && p.SourcePhotoId == source, ct))
                        return new(400, "Already in this album.");
                    photo.SourcePhotoId = source;
                    photo.Url = post.Url;
                    photo.Caption = post.Caption;
                    photo.Location = post.Location;
                    photo.AspectRatio = post.AspectRatio;
                }
                else
                {
                    var upload = await storage.StoreAsync(input?.File, albumId, ct);
                    if (upload.Photo is null) return new(400, upload.Error);
                    stored = upload.Photo;
                    photo.Url = stored.Key;
                    photo.Caption = Clean(input?.Caption);
                    photo.Location = Clean(input?.Location);
                }

                var last = await db.Photos.Where(p => p.AlbumId == albumId && p.RemovedAt == null).MaxAsync(p => (int?)p.SortOrder, ct) ?? -1;
                if (last >= short.MaxValue) return new(400, "This gallery is full.");
                photo.SortOrder = (short)(last + 1);
                db.Photos.Add(photo);
                try { await db.SaveChangesAsync(ct); }
                catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 } sql &&
                    sql.Message.Contains("UX_photos_shared_once", StringComparison.OrdinalIgnoreCase))
                { return new(400, "Already in this album."); }

                return new(201, NewId: photo.Id);
            }, ct);
            committed = result.Status == 201;
            return result;
        }
        finally { if (!committed) storage.Delete(stored); }
    }

    public Task<GalleryResult> EditPhotoAsync(int userId, int id, AlbumPhotoInput input, CancellationToken ct) =>
        WritePhotoAsync(userId, id, async (access, photo) =>
        {
            if (photo.UserId != userId) return new(404);
            photo.Caption = Clean(input.Caption);
            photo.Location = Clean(input.Location);
            photo.Look = input.Look;
            photo.Size = input.Size;
            photo.Rotation = input.Rotation;
            await db.SaveChangesAsync(ct);
            return new(204);
        }, ct);

    public Task<GalleryResult> DeletePhotoAsync(int userId, int id, CancellationToken ct) =>
        WritePhotoAsync(userId, id, async (access, photo) =>
        {
            if (photo.UserId != userId) return new(404);
            photo.RemovedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return new(204);
        }, ct);

    public Task<GalleryResult> TagsAsync(int userId, int id, PhotoTagsInput input, CancellationToken ct) =>
        WritePhotoAsync(userId, id, async (access, photo) =>
        {
            var users = input.UserIds.Distinct().ToArray();
            var joined = await db.RoomMembers.CountAsync(m => m.RoomId == access.RoomId && m.Status == "joined" &&
                m.UserId.HasValue && users.Contains(m.UserId.Value), ct);
            if (joined != users.Length) return new(400, "Only joined members of this room can be tagged.");
            await db.PhotoTags.Where(t => t.PhotoId == id).ExecuteDeleteAsync(ct);
            db.PhotoTags.AddRange(users.Select(member => new PhotoTag { PhotoId = id, UserId = member }));
            await db.SaveChangesAsync(ct);
            return new(204);
        }, ct);

    public Task<GalleryResult> LikeAsync(int userId, int id, CancellationToken ct) =>
        WritePhotoAsync(userId, id, async (access, photo) =>
        {
            var liked = await db.PhotoLikes.Where(l => l.PhotoId == id && l.UserId == userId).ExecuteDeleteAsync(ct) == 0;
            if (liked)
            {
                db.PhotoLikes.Add(new PhotoLike { PhotoId = id, UserId = userId });
                await db.SaveChangesAsync(ct);
            }
            return new(200);
        }, ct);

    public Task<GalleryResult> OrderAsync(int userId, int id, PhotoOrderInput input, CancellationToken ct) =>
        WriteAsync(userId, id, async access =>
        {
            var photos = await db.Photos.Where(p => p.AlbumId == id && p.RemovedAt == null).ToDictionaryAsync(p => p.Id, ct);
            if (input.PhotoIds.Length > short.MaxValue + 1 || input.PhotoIds.Length != photos.Count ||
                input.PhotoIds.Distinct().Count() != photos.Count || input.PhotoIds.Any(p => !photos.ContainsKey(p)))
                return new(400, "Send every visible photo in this album exactly once.");
            for (var i = 0; i < input.PhotoIds.Length; i++) photos[input.PhotoIds[i]].SortOrder = (short)i;
            await db.SaveChangesAsync(ct);
            return new(204);
        }, ct);

    public Task<GalleryResult> StyleAsync(int userId, int id, AlbumStyleInput input, CancellationToken ct) =>
        WriteAsync(userId, id, async access =>
        {
            var album = await db.Albums.SingleAsync(a => a.Id == id, ct);
            album.Title = input.Title.Trim();
            if (album.Title.Length == 0) return new(400, "Enter a gallery title.");
            album.StickyNote = Clean(input.StickyNote);
            album.Theme = input.Theme;
            album.Layout = input.Layout;
            album.Background = input.Background.ToUpperInvariant();
            album.Accent = input.Accent.ToUpperInvariant();
            album.Texture = input.Texture;
            album.Frame = input.Frame;
            album.ShowTape = input.ShowTape;
            album.ShowPins = input.ShowPins;
            album.ShowDoodles = input.ShowDoodles;
            album.ShowExtras = input.ShowExtras;
            await db.SaveChangesAsync(ct);
            return new(204);
        }, ct);

    public Task<GalleryResult> ReportAsync(int userId, int id, PhotoReportInput input, CancellationToken ct) =>
        WritePhotoAsync(userId, id, async (access, photo) =>
        {
            if (!(await settings.GetAsync(ct)).PhotoReporting) return new(400, "Photo reporting is disabled.");
            if (await db.Reports.AnyAsync(r => r.PhotoId == id && r.ReporterId == userId && r.Status == "open", ct))
                return new(400, "You already reported this photo.");
            db.Reports.Add(new Report { PhotoId = id, ReporterId = userId, Reason = input.Reason, Context = Clean(input.Context) });
            await db.SaveChangesAsync(ct);
            return new(204);
        }, ct);

    private async Task<GalleryResult> WritePhotoAsync(int userId, int photoId, Func<Access, Photo, Task<GalleryResult>> action, CancellationToken ct)
    {
        var albumId = await db.Photos.AsNoTracking().Where(p => p.Id == photoId && p.AlbumId != null && p.RemovedAt == null)
            .Select(p => p.AlbumId).SingleOrDefaultAsync(ct);
        if (albumId is null) return new(404);
        return await WriteAsync(userId, albumId.Value, async access =>
        {
            var photo = await db.Photos.SingleOrDefaultAsync(p => p.Id == photoId && p.AlbumId == access.Id && p.RemovedAt == null, ct);
            return photo is null ? new(404) : await action(access, photo);
        }, ct);
    }

    private async Task<GalleryResult> WriteAsync(int userId, int albumId, Func<Access, Task<GalleryResult>> action, CancellationToken ct)
    {
        var allowed = Joined(userId).AsNoTracking().Where(a => a.Id == albumId);
        if (!await allowed.AnyAsync(ct)) return new(404);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var resource = $"Gather.Album.{albumId}";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @lock int;
            EXEC @lock = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
            IF @lock < 0 THROW 50004, 'Could not lock the gallery.', 1;
            """, ct);
        var access = await allowed.Select(a => new Access(a.Id, a.RoomId, a.Room.Moderation)).SingleOrDefaultAsync(ct);
        if (access is null) return new(404);
        if (access.Moderation != "active") return new(400, "This room is suspended. Its gallery is read-only.");
        var result = await action(access);
        if (result.Status < 300) await transaction.CommitAsync(ct);
        return result;
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
