using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

/// <summary>Database rules for reports.</summary>
public class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ToTable("reports", table =>
        {
            table.HasCheckConstraint("CK_reports_reason", "[reason] IN ('no_permission', 'inappropriate', 'harassment', 'spam', 'other')");
            table.HasCheckConstraint("CK_reports_status", "[status] IN ('open', 'dismissed', 'removed')");
            table.HasCheckConstraint("CK_reports_one_target", "(CASE WHEN photo_id IS NULL THEN 0 ELSE 1 END + CASE WHEN room_id IS NULL THEN 0 ELSE 1 END + CASE WHEN listing_id IS NULL THEN 0 ELSE 1 END) = 1");
            table.HasCheckConstraint("CK_reports_reviewed", "status = 'open' OR (reviewed_by IS NOT NULL AND reviewed_at IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.ReporterId).HasColumnType("int");
        builder.Property(x => x.PhotoId).HasColumnType("int");
        builder.Property(x => x.RoomId).HasColumnType("int");
        builder.Property(x => x.ListingId).HasColumnType("int");
        builder.Property(x => x.Reason).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Context).HasMaxLength(300).HasColumnType("nvarchar(300)");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("open");
        builder.Property(x => x.ReviewedBy).HasColumnType("int");
        builder.Property(x => x.ReviewedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Reporter).WithMany().HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_reports_reporter_id");
        builder.HasOne(x => x.Photo).WithMany(x => x.Reports).HasForeignKey(x => x.PhotoId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_reports_photo_id");
        builder.HasOne(x => x.Room).WithMany(x => x.Reports).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_reports_room_id");
        builder.HasOne(x => x.Listing).WithMany(x => x.Reports).HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_reports_listing_id");
        builder.HasOne(x => x.ReviewedByUser).WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_reports_reviewed_by");

        builder.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("IX_reports_status_created_at");
    }
}

/// <summary>Database rules for site_settings.</summary>
public class SiteSettingConfiguration : IEntityTypeConfiguration<SiteSetting>
{
    public void Configure(EntityTypeBuilder<SiteSetting> builder)
    {
        builder.ToTable("site_settings", table =>
        {
            table.HasCheckConstraint("CK_site_settings_single_row", "settings_id = 1");
            table.HasCheckConstraint("CK_site_settings_participants", "max_participants >= 2");
            table.HasCheckConstraint("CK_site_settings_prices", "partner_monthly_price > 0 AND partner_yearly_price > 0");
        });
        builder.HasKey(x => x.SettingsId);

        builder.Property(x => x.SettingsId).HasColumnType("tinyint").ValueGeneratedNever();
        builder.Property(x => x.SiteName).HasMaxLength(60).HasColumnType("nvarchar(60)").HasDefaultValue("Gather");
        builder.Property(x => x.ContactEmail).HasMaxLength(254).HasColumnType("nvarchar(254)");
        builder.Property(x => x.LogoUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.PrimaryColor).HasMaxLength(7).HasColumnType("char(7)").HasDefaultValue("#3347FF");
        builder.Property(x => x.SecondaryColor).HasMaxLength(7).HasColumnType("char(7)").HasDefaultValue("#FFE17A");
        builder.Property(x => x.HeroTitle).HasMaxLength(140).HasColumnType("nvarchar(140)");
        builder.Property(x => x.HeroDescription).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.HeroImageUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.SectionText).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.FeatureText).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.PartnerMonthlyPrice).HasColumnType("decimal(10,2)").HasDefaultValue(15m);
        builder.Property(x => x.PartnerYearlyPrice).HasColumnType("decimal(10,2)").HasDefaultValue(150m);
        builder.Property(x => x.MaxParticipants).HasColumnType("smallint").HasDefaultValue((short)20);
        builder.Property(x => x.MaintenanceMode).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.SignupsOpen).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.RequireVerification).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.GalleriesOn).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.MeetingsOn).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.ReviewNewPlaces).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.PhotoReportingOn).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.SealedVoting).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.WeeklyDigest).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.UpdatedBy).HasColumnType("int");
        builder.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.UpdatedByUser).WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_site_settings_updated_by");

        builder.HasData(
            new SiteSetting { SettingsId = 1, UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) });
    }
}
