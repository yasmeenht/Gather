using System.ComponentModel.DataAnnotations;
using MasterpieceMVC.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services.Admin;

public sealed record SiteSettingsData(
    [Required, StringLength(60)] string Name,
    [StringLength(254), EmailAddress] string? Contact,
    [StringLength(500)] string? Logo,
    bool Maintenance,
    [Required, RegularExpression("#[0-9a-fA-F]{6}")] string Primary,
    [Required, RegularExpression("#[0-9a-fA-F]{6}")] string Secondary,
    [StringLength(140)] string? HeroTitle,
    [StringLength(500)] string? HeroDescription,
    [StringLength(500)] string? HeroImage,
    [StringLength(500)] string? SectionText,
    [StringLength(500)] string? FeatureText,
    [Range(2, short.MaxValue)] short MaxParticipants,
    bool Galleries, bool Zoom, bool Signups, bool Verification, bool ReviewPlaces,
    bool PhotoReporting, bool SealedVoting, bool Digest);

public class SiteSettingsService(GatherDbContext db, IMemoryCache cache)
{
    private const string CacheKey = "Gather.SiteSettings";
    private static readonly SemaphoreSlim CacheGate = new(1);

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
                    s.FeatureText, s.MaxParticipants, s.GalleriesOn, s.MeetingsOn, s.SignupsOpen, s.RequireVerification,
                    s.ReviewNewPlaces, s.PhotoReportingOn, s.SealedVoting, s.WeeklyDigest)).SingleAsync(ct);
            return cache.Set(CacheKey, settings, TimeSpan.FromMinutes(5));
        }
        finally
        {
            CacheGate.Release();
        }
    }

    public async Task<AdminDecision> SaveAsync(SiteSettingsData input, int actor, CancellationToken ct)
    {
        if (!AdminUrls.IsHttp(input.Logo) || !AdminUrls.IsHttp(input.HeroImage))
            return new(400, "Images need an http or https URL.");

        await CacheGate.WaitAsync(ct);
        try
        {
            var row = await db.SiteSettings.FindAsync([(byte)1], ct);
            if (row is null) return new(404);
            row.SiteName = input.Name.Trim();
            row.ContactEmail = AdminUrls.Optional(input.Contact);
            row.LogoUrl = AdminUrls.Optional(input.Logo);
            row.MaintenanceMode = input.Maintenance;
            row.PrimaryColor = input.Primary.ToUpperInvariant();
            row.SecondaryColor = input.Secondary.ToUpperInvariant();
            row.HeroTitle = AdminUrls.Optional(input.HeroTitle);
            row.HeroDescription = AdminUrls.Optional(input.HeroDescription);
            row.HeroImageUrl = AdminUrls.Optional(input.HeroImage);
            row.SectionText = AdminUrls.Optional(input.SectionText);
            row.FeatureText = AdminUrls.Optional(input.FeatureText);
            row.MaxParticipants = input.MaxParticipants;
            row.GalleriesOn = input.Galleries;
            row.MeetingsOn = input.Zoom;
            row.SignupsOpen = input.Signups;
            row.RequireVerification = input.Verification;
            row.ReviewNewPlaces = input.ReviewPlaces;
            row.PhotoReportingOn = input.PhotoReporting;
            row.SealedVoting = input.SealedVoting;
            row.WeeklyDigest = input.Digest;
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
