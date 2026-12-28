using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services.Admin;

public sealed record SiteSettingsData(
    [StringLength(60)] string? Name,
    [StringLength(254), EmailAddress] string? Contact,
    [StringLength(500)] string? Logo,
    [property: JsonRequired] bool Maintenance,
    string? Primary,
    string? Secondary,
    [StringLength(140)] string? HeroTitle,
    [StringLength(500)] string? HeroDescription,
    [StringLength(500)] string? HeroImage,
    [StringLength(500)] string? SectionText,
    [StringLength(500)] string? FeatureText,
    [property: JsonRequired] [Range(2, short.MaxValue)] short? MaxParticipants,
    [property: JsonRequired] bool Galleries,
    bool Zoom,
    [property: JsonRequired] bool Signups,
    bool Verification,
    [property: JsonRequired] bool ReviewPlaces,
    [property: JsonRequired] bool PhotoReporting,
    bool SealedVoting,
    bool? Digest, bool? Jitsi = null, bool JitsiReady = false);

public class SiteSettingsService(GatherDbContext db, IMemoryCache cache, JitsiMeetings? jitsi = null)
{
    private const string CacheKey = "Gather.SiteSettings";
    private static readonly SemaphoreSlim CacheGate = new(1);

    // Admission decisions must see the latest commit, even when another server changed the settings.
    public static Task<bool> AllowsRegistrationAsync(GatherDbContext db) =>
        db.SiteSettings.AnyAsync(s => s.SettingsId == 1 && s.SignupsOpen && !s.MaintenanceMode);

    /// <summary>What the sign-up pages say before anybody fills them in.</summary>
    public Task<bool> SignupsOpenAsync() => AllowsRegistrationAsync(db);

    public static Task<bool> MaintenanceAsync(GatherDbContext db, CancellationToken ct) =>
        db.SiteSettings.Where(s => s.SettingsId == 1).Select(s => s.MaintenanceMode).SingleAsync(ct);

    // Call only while holding the room lock. Pending invitations do not take a seat.
    public static async Task<bool> IsFullAsync(GatherDbContext db, int roomId)
    {
        var joined = await db.RoomMembers.CountAsync(m => m.RoomId == roomId && m.Status == "joined");
        // An event has the number of guests its organiser counts on, next to its customer. The site limit is for groups that vote.
        if (await db.Rooms.Where(row => row.Id == roomId && row.GatherType == "other").Select(row => row.GuestCount).SingleOrDefaultAsync() is { } guests)
            return joined >= guests + 1;
        var limit = await db.SiteSettings.Where(s => s.SettingsId == 1).Select(s => s.MaxParticipants).SingleAsync();
        return joined >= limit;
    }

    public async Task<SiteSettingsData> GetAsync(CancellationToken ct)
    {
        if (cache.TryGetValue<SiteSettingsData>(CacheKey, out var current) && current is not null)
            return current;

        await CacheGate.WaitAsync(ct);
        try
        {
            if (cache.TryGetValue<SiteSettingsData>(CacheKey, out current) && current is not null)
                return current;
            var settings = await db.SiteSettings.AsNoTracking().Where(s => s.SettingsId == 1)
                .Select(s => new SiteSettingsData(s.SiteName, s.ContactEmail, s.LogoUrl, s.MaintenanceMode,
                    s.PrimaryColor, s.SecondaryColor, s.HeroTitle, s.HeroDescription, s.HeroImageUrl, s.SectionText,
                    s.FeatureText, s.MaxParticipants == short.MaxValue ? null : s.MaxParticipants, s.GalleriesOn, s.MeetingsOn, s.SignupsOpen, true,
                    s.ReviewNewPlaces, s.PhotoReportingOn, true, s.WeeklyDigest, s.MeetingsOn, jitsi != null && jitsi.Ready)).SingleAsync(ct);
            return cache.Set(CacheKey, settings, TimeSpan.FromMinutes(5));
        }
        finally
        {
            CacheGate.Release();
        }
    }

    public async Task<AdminDecision> SaveAsync(SiteSettingsData input, int actor, CancellationToken ct)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, actor, ct)) return new(403);
        if (input.MaxParticipants is < 2) return new(400, "A Gather needs at least two places.");

        await CacheGate.WaitAsync(ct);
        try
        {
            var row = await db.SiteSettings.FindAsync([(byte)1], ct);
            if (row is null) return new(404);
            // Keep legacy presentation fields intact when the new form omits them.
            row.MaintenanceMode = input.Maintenance;
            // The non-null SQL smallint column uses its technical ceiling for no custom limit.
            row.MaxParticipants = input.MaxParticipants ?? short.MaxValue;
            row.GalleriesOn = input.Galleries;
            row.SignupsOpen = input.Signups;
            row.RequireVerification = true;
            row.ReviewNewPlaces = input.ReviewPlaces;
            row.PhotoReportingOn = input.PhotoReporting;
            row.SealedVoting = true;
            if (input.Jitsi.HasValue) row.MeetingsOn = input.Jitsi.Value;
            if (input.Digest.HasValue) row.WeeklyDigest = input.Digest.Value;
            row.UpdatedBy = actor;
            row.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            cache.Remove(CacheKey);
            return new(204);
        }
        finally
        {
            CacheGate.Release();
        }
    }
}
