using MasterpieceMVC.Services.Accounts;
using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Admin;

/// <summary>Kind is "Photo", "Room" or "Listing"; Subject names the reported album, room or partner.</summary>
public sealed record AdminReportRow(int Id, string Kind, string Subject, string Why, string Date, string Status, string? Photo, string Caption);

public class ReportService(GatherDbContext db)
{
    public async Task<AdminPage<AdminReportRow>> ListAsync(string? status, int page, int size, CancellationToken ct)
    {
        var reports = db.Reports.AsNoTracking();
        var filter = status?.Trim().ToLowerInvariant();
        if (filter is "open" or "dismissed" or "removed") reports = reports.Where(r => r.Status == filter);
        var paging = await AdminPaging.CountAsync(reports, page, size, ct);
        var rows = await ReadAsync(reports.OrderByDescending(r => r.Status == "open").ThenByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
            .Skip((paging.Page - 1) * paging.Size).Take(paging.Size), ct);
        return new(paging.Total, paging.Page, paging.Size, rows);
    }

    public async Task<AdminReportRow?> FindAsync(int id, CancellationToken ct) =>
        (await ReadAsync(db.Reports.AsNoTracking().Where(r => r.Id == id), ct)).SingleOrDefault();

    private static async Task<List<AdminReportRow>> ReadAsync(IQueryable<Report> reports, CancellationToken ct)
    {
        var records = await reports.Select(r => new
        {
            r.Id, r.PhotoId, r.RoomId, r.ListingId, r.Reason, r.Context, r.CreatedAt, r.Status,
            Room = r.Room == null ? null : r.Room.Name,
            Album = r.Photo == null || r.Photo.Album == null ? null : r.Photo.Album.Title,
            Caption = r.Photo == null ? null : r.Photo.Caption,
            Partner = r.Listing == null ? null : r.Listing.Partner.Name
        }).ToListAsync(ct);
        return records.Select(r => new AdminReportRow(
            r.Id, r.PhotoId != null ? "Photo" : r.RoomId != null ? "Room" : "Listing",
            r.PhotoId != null ? r.Album ?? r.Caption ?? $"Photo #{r.PhotoId}" : r.Room ?? r.Partner ?? $"Listing #{r.ListingId}",
            ReasonLabel(r.Reason) + (string.IsNullOrEmpty(r.Context) ? "" : " · " + r.Context),
            r.CreatedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), AdminPaging.Label(r.Status),
            r.PhotoId is { } photo ? $"/media/photos/{photo}" : null, r.Caption ?? "")).ToList();
    }

    public async Task<AdminDecision> ResolveAsync(int id, string? action, int reviewer, CancellationToken ct)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, reviewer, ct)) return new(403);
        if (action is not ("dismiss" or "remove")) return new(400, "Choose dismiss or remove.");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @lock int;
            EXEC @lock = sys.sp_getapplock @Resource = N'Gather.ReportResolution',
                @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
            IF @lock < 0 THROW 50003, 'Could not lock report resolution.', 1;
            """, ct);
        var report = await db.Reports.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
        if (report is null) return new(404);
        if (report.Status != "open") return new(409, "This report has already been resolved.");

        var now = DateTime.UtcNow;
        var status = action == "remove" ? "removed" : "dismissed";
        if (action == "remove")
        {
            if (report.PhotoId is { } photo)
                await db.Photos.Where(p => p.Id == photo && p.RemovedAt == null)
                    .ExecuteUpdateAsync(set => set.SetProperty(p => p.RemovedAt, now), ct);
            else if (report.RoomId is { } room)
                await db.Rooms.Where(r => r.Id == room).ExecuteUpdateAsync(set => set
                    .SetProperty(r => r.Moderation, "suspended").SetProperty(r => r.ModerationReason, report.Reason), ct);
            else if (report.ListingId is { } listing)
                await db.Listings.Where(l => l.Id == listing).ExecuteUpdateAsync(set => set
                    .SetProperty(l => l.Moderation, "hidden").SetProperty(l => l.HiddenReason, report.Reason)
                    .SetProperty(l => l.ModeratedBy, reviewer).SetProperty(l => l.ReviewRequestedAt, (DateTime?)null), ct);
        }

        var open = db.Reports.Where(r => r.Status == "open");
        var sameTarget = report.PhotoId is { } photoId ? open.Where(r => r.PhotoId == photoId) :
            report.RoomId is { } roomId ? open.Where(r => r.RoomId == roomId) : open.Where(r => r.ListingId == report.ListingId);
        await sameTarget.ExecuteUpdateAsync(set => set.SetProperty(r => r.Status, status)
            .SetProperty(r => r.ReviewedBy, reviewer).SetProperty(r => r.ReviewedAt, now), ct);
        await transaction.CommitAsync(ct);
        return new(204);
    }

    private static string ReasonLabel(string reason) => reason switch
    {
        "no_permission" => "Shared without permission",
        "inappropriate" => "Inappropriate content",
        "harassment" => "Harassment or hate",
        "spam" => "Spam",
        _ => "Other"
    };
}
