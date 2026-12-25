using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

/// <summary>Database rules for partner_applications.</summary>
public class PartnerApplicationConfiguration : IEntityTypeConfiguration<PartnerApplication>
{
    public void Configure(EntityTypeBuilder<PartnerApplication> builder)
    {
        builder.ToTable("partner_applications", table =>
        {
            table.HasCheckConstraint("CK_partner_applications_partner_type", "[partner_type] IN ('restaurant', 'activity', 'guide', 'events')");
            table.HasCheckConstraint("CK_partner_applications_status", "[status] IN ('pending', 'approved', 'rejected')");
            table.HasCheckConstraint("CK_partner_applications_price_range", "[price_range] IN ('low', 'medium', 'high')");
            table.HasCheckConstraint("CK_partner_applications_group_size", "[group_size] IN ('up_to_6', '7_to_15', '16_plus')");
            table.HasCheckConstraint("CK_partner_applications_guide_whatsapp", "partner_type <> 'guide' OR whatsapp IS NOT NULL");
            table.HasCheckConstraint("CK_partner_applications_answers_json", "ISJSON(answers) = 1");
            table.HasCheckConstraint("CK_partner_applications_decided", "status = 'pending' OR (reviewed_by IS NOT NULL AND reviewed_at IS NOT NULL)");
            table.HasCheckConstraint("CK_partner_applications_reject_reason", "status <> 'rejected' OR decision_reason IS NOT NULL");
            table.HasCheckConstraint("CK_partner_applications_business_location", "partner_type = 'guide' OR (area IS NOT NULL AND map_url IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.UserId).HasColumnType("int");
        builder.Property(x => x.PartnerType).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("pending");
        builder.Property(x => x.OwnerName).HasMaxLength(100).HasColumnType("nvarchar(100)");
        builder.Property(x => x.BusinessName).HasMaxLength(120).HasColumnType("nvarchar(120)");
        builder.Property(x => x.Email).HasMaxLength(254).HasColumnType("nvarchar(254)");
        builder.Property(x => x.Phone).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Whatsapp).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.CityId).HasColumnType("int");
        builder.Property(x => x.Area).HasMaxLength(140).HasColumnType("nvarchar(140)");
        builder.Property(x => x.StreetAddress).HasMaxLength(200).HasColumnType("nvarchar(200)");
        builder.Property(x => x.MapUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.PriceRange).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.GroupSize).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Answers).HasMaxLength(4000).HasColumnType("nvarchar(4000)");
        builder.Property(x => x.ConsentedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.SubmittedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.DecisionReason).HasMaxLength(1500).HasColumnType("nvarchar(1500)");
        builder.Property(x => x.ReviewedBy).HasColumnType("int");
        builder.Property(x => x.ReviewedAt).HasColumnType("datetime2(0)");

        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_applications_user_id");
        builder.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_applications_city_id");
        builder.HasOne(x => x.ReviewedByUser).WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_applications_reviewed_by");

        builder.HasIndex(x => new { x.Status, x.PartnerType }).HasDatabaseName("IX_partner_applications_status_partner_type");
    }
}

/// <summary>Database rules for application_proofs.</summary>
public class ApplicationProofConfiguration : IEntityTypeConfiguration<ApplicationProof>
{
    public void Configure(EntityTypeBuilder<ApplicationProof> builder)
    {
        builder.ToTable("application_proofs", table =>
        {
            table.HasCheckConstraint("CK_application_proofs_kind", "[kind] IN ('registration', 'permit', 'license', 'insurance', 'authority', 'portfolio')");
            table.HasCheckConstraint("CK_application_proofs_has_value", "text_value IS NOT NULL OR file_path IS NOT NULL");
            table.HasCheckConstraint("CK_application_proofs_size", "size_bytes BETWEEN 1 AND 1048576");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.ApplicationId).HasColumnType("int");
        builder.Property(x => x.Kind).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.TextValue).HasMaxLength(300).HasColumnType("nvarchar(300)");
        builder.Property(x => x.FileName).HasMaxLength(200).HasColumnType("nvarchar(200)");
        builder.Property(x => x.FilePath).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.SizeBytes).HasColumnType("int");
        builder.Property(x => x.UploadedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Application).WithMany(x => x.ApplicationProofs).HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_application_proofs_application_id");

        builder.HasIndex(x => new { x.ApplicationId, x.Kind }).IsUnique().HasDatabaseName("UQ_application_proofs_application_id_kind");
    }
}

/// <summary>Database rules for partners.</summary>
public class PartnerConfiguration : IEntityTypeConfiguration<Partner>
{
    public void Configure(EntityTypeBuilder<Partner> builder)
    {
        builder.ToTable("partners", table =>
        {
            table.HasCheckConstraint("CK_partners_partner_type", "[partner_type] IN ('restaurant', 'activity', 'guide', 'events')");
            table.HasCheckConstraint("CK_partners_status", "[status] IN ('active', 'suspended')");
            table.HasCheckConstraint("CK_partners_price_range", "[price_range] IN ('low', 'medium', 'high')");
            table.HasCheckConstraint("CK_partners_group", "min_group >= 1 AND max_group >= min_group");
            table.HasCheckConstraint("CK_partners_seats", "total_seats >= max_group");
            table.HasCheckConstraint("CK_partners_gather_seats", "gather_seats >= 1");
            table.HasCheckConstraint("CK_partners_visit", "visit_minutes BETWEEN 30 AND 480");
            table.HasCheckConstraint("CK_partners_tours", "tour_notice_hours BETWEEN 0 AND 720 AND tours_per_day BETWEEN 1 AND 5");
            table.HasCheckConstraint("CK_partners_pin", "latitude BETWEEN -90 AND 90 AND longitude BETWEEN -180 AND 180");
            table.HasCheckConstraint("CK_partners_suspended_hidden", "status = 'active' OR is_published = 0");
            table.HasCheckConstraint("CK_partners_suspended_reason", "status = 'active' OR suspension_reason IS NOT NULL");
            table.HasCheckConstraint("CK_partners_publish_ready", "is_published = 0 OR setup_done_at IS NOT NULL");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.ApplicationId).HasColumnType("int");
        builder.Property(x => x.OwnerId).HasColumnType("int");
        builder.Property(x => x.PartnerType).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("active");
        builder.Property(x => x.SuspensionReason).HasMaxLength(1500).HasColumnType("nvarchar(1500)");
        builder.Property(x => x.IsPublished).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.SetupStep).HasColumnType("tinyint").HasDefaultValue((byte)0);
        builder.Property(x => x.SetupDoneAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.Name).HasMaxLength(120).HasColumnType("nvarchar(120)");
        builder.Property(x => x.Tagline).HasMaxLength(140).HasColumnType("nvarchar(140)");
        builder.Property(x => x.Description).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.Category).HasMaxLength(80).HasColumnType("nvarchar(80)");
        builder.Property(x => x.PriceRange).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.ServiceCityIdsJson).HasMaxLength(500);
        builder.Property(x => x.CityId).HasColumnType("int");
        builder.Property(x => x.Area).HasMaxLength(140).HasColumnType("nvarchar(140)");
        builder.Property(x => x.StreetAddress).HasMaxLength(200).HasColumnType("nvarchar(200)");
        builder.Property(x => x.Landmark).HasMaxLength(140).HasColumnType("nvarchar(140)");
        builder.Property(x => x.MapUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.MandatoryFeePerPerson).HasPrecision(10, 2).HasDefaultValue(0m);
        builder.Property(x => x.Latitude).HasColumnType("decimal(9,6)");
        builder.Property(x => x.Longitude).HasColumnType("decimal(9,6)");
        builder.Property(x => x.Email).HasMaxLength(254).HasColumnType("nvarchar(254)");
        builder.Property(x => x.Phone).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Whatsapp).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.ExperienceYears).HasColumnType("tinyint");
        builder.Property(x => x.MinGroup).HasColumnType("smallint");
        builder.Property(x => x.MaxGroup).HasColumnType("smallint");
        builder.Property(x => x.TotalSeats).HasColumnType("smallint");
        builder.Property(x => x.GatherSeats).HasColumnType("smallint");
        builder.Property(x => x.VisitMinutes).HasColumnType("smallint").HasDefaultValue((short)120);
        builder.Property(x => x.TourNoticeHours).HasColumnType("smallint").HasDefaultValue((short)24);
        builder.Property(x => x.ToursPerDay).HasColumnType("tinyint").HasDefaultValue((byte)1);
        builder.Property(x => x.EmailAlerts).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.AutoReply).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.ShowPrices).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.AcceptGroups).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.BookingUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Application).WithOne(x => x.Partner).HasForeignKey<Partner>(x => x.ApplicationId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partners_application_id");
        builder.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partners_owner_id");
        builder.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partners_city_id");

        builder.HasIndex(x => new { x.PartnerType, x.IsPublished }).HasDatabaseName("IX_partners_partner_type_is_published");
    }
}

/// <summary>Database rules for partner_subscriptions.</summary>
public class PartnerSubscriptionConfiguration : IEntityTypeConfiguration<PartnerSubscription>
{
    public void Configure(EntityTypeBuilder<PartnerSubscription> builder)
    {
        builder.ToTable("partner_subscriptions", table =>
        {
            table.HasCheckConstraint("CK_partner_subscriptions_plan_code", "[plan_code] IN ('trial', 'monthly', 'yearly')");
            table.HasCheckConstraint("CK_partner_subscriptions_status", "[status] IN ('pending', 'active', 'rejected')");
            table.HasCheckConstraint("CK_partner_subscriptions_payment", "(plan_code = 'trial' AND price = 0) OR (plan_code <> 'trial' AND price > 0 AND payment_reference IS NOT NULL)");
            table.HasCheckConstraint("CK_partner_subscriptions_period", "(status = 'active' AND starts_on IS NOT NULL AND ends_on IS NOT NULL AND ends_on >= starts_on) OR (status <> 'active' AND starts_on IS NULL AND ends_on IS NULL)");
            table.HasCheckConstraint("CK_partner_subscriptions_reviewed", "status = 'pending' OR (reviewed_by IS NOT NULL AND reviewed_at IS NOT NULL)");
            table.HasCheckConstraint("CK_partner_subscriptions_reject_reason", "status <> 'rejected' OR reason IS NOT NULL");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.PlanCode).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Price).HasColumnType("decimal(10,2)");
        builder.Property(x => x.PaymentReference).HasMaxLength(100).HasColumnType("nvarchar(100)");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("pending");
        builder.Property(x => x.Reason).HasMaxLength(1500).HasColumnType("nvarchar(1500)");
        builder.Property(x => x.StartsOn).HasColumnType("date");
        builder.Property(x => x.EndsOn).HasColumnType("date");
        builder.Property(x => x.ReviewedBy).HasColumnType("int");
        builder.Property(x => x.ReviewedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Partner).WithMany(x => x.PartnerSubscriptions).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_subscriptions_partner_id");
        builder.HasOne(x => x.ReviewedByUser).WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_subscriptions_reviewed_by");

        builder.HasIndex(x => x.PartnerId, "UX_partner_subscriptions_one_pending").IsUnique().HasFilter("status = 'pending'");
        builder.HasIndex(x => x.PartnerId, "UX_partner_subscriptions_one_trial").IsUnique().HasFilter("plan_code = 'trial' AND status <> 'rejected'");
        builder.HasIndex(x => new { x.PartnerId, x.EndsOn }).HasDatabaseName("IX_partner_subscriptions_partner_id_ends_on");
        builder.HasIndex(x => x.Status).HasDatabaseName("IX_partner_subscriptions_status");
    }
}

/// <summary>Database rules for partner_hours.</summary>
public class PartnerHourConfiguration : IEntityTypeConfiguration<PartnerHour>
{
    public void Configure(EntityTypeBuilder<PartnerHour> builder)
    {
        builder.ToTable("partner_hours", table =>
        {
            table.HasCheckConstraint("CK_partner_hours_weekday", "weekday BETWEEN 0 AND 6");
            table.HasCheckConstraint("CK_partner_hours_open_times", "is_closed = 1 OR (opens_at IS NOT NULL AND closes_at IS NOT NULL AND opens_at <> closes_at)");
        });
        builder.HasKey(x => new { x.PartnerId, x.Weekday });

        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.Weekday).HasColumnType("tinyint");
        builder.Property(x => x.IsClosed).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.OpensAt).HasColumnType("time(0)");
        builder.Property(x => x.ClosesAt).HasColumnType("time(0)");
        builder.Property(x => x.RooftopOpensAt).HasColumnType("time(0)");

        builder.HasOne(x => x.Partner).WithMany(x => x.PartnerHours).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_hours_partner_id");
    }
}

/// <summary>Database rules for partner_closed_days.</summary>
public class PartnerClosedDayConfiguration : IEntityTypeConfiguration<PartnerClosedDay>
{
    public void Configure(EntityTypeBuilder<PartnerClosedDay> builder)
    {
        builder.ToTable("partner_closed_days");
        builder.HasKey(x => new { x.PartnerId, x.ClosedOn });

        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.ClosedOn).HasColumnType("date");
        builder.Property(x => x.Note).HasColumnType("nvarchar(120)").HasMaxLength(120);

        builder.HasOne(x => x.Partner).WithMany(x => x.ClosedDays).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_closed_days_partner_id");
    }
}

/// <summary>Database rules for partner_seat_windows.</summary>
public class PartnerSeatWindowConfiguration : IEntityTypeConfiguration<PartnerSeatWindow>
{
    public void Configure(EntityTypeBuilder<PartnerSeatWindow> builder)
    {
        builder.ToTable("partner_seat_windows", table =>
        {
            table.HasCheckConstraint("CK_partner_seat_windows_days", "days BETWEEN 1 AND 127");
            table.HasCheckConstraint("CK_partner_seat_windows_times", "from_time <> to_time");
            table.HasCheckConstraint("CK_partner_seat_windows_seats", "seats >= 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.Days).HasColumnType("tinyint");
        builder.Property(x => x.FromTime).HasColumnType("time(0)");
        builder.Property(x => x.ToTime).HasColumnType("time(0)");
        builder.Property(x => x.Seats).HasColumnType("smallint");

        builder.HasOne(x => x.Partner).WithMany(x => x.SeatWindows).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_seat_windows_partner_id");
        builder.HasIndex(x => x.PartnerId).HasDatabaseName("IX_partner_seat_windows_partner_id");
    }
}

/// <summary>Database rules for partner_tags.</summary>
public class PartnerTagConfiguration : IEntityTypeConfiguration<PartnerTag>
{
    public void Configure(EntityTypeBuilder<PartnerTag> builder)
    {
        builder.ToTable("partner_tags");
        builder.HasKey(x => new { x.PartnerId, x.TagId });

        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.TagId).HasColumnType("int");

        builder.HasOne(x => x.Partner).WithMany(x => x.PartnerTags).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_tags_partner_id");
        builder.HasOne(x => x.Tag).WithMany().HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_tags_tag_id");
    }
}

/// <summary>Database rules for partner_daily_stats.</summary>
public class PartnerDailyStatConfiguration : IEntityTypeConfiguration<PartnerDailyStat>
{
    public void Configure(EntityTypeBuilder<PartnerDailyStat> builder)
    {
        builder.ToTable("partner_daily_stats");
        builder.HasKey(x => new { x.PartnerId, x.StatDate });

        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.StatDate).HasColumnType("date");
        builder.Property(x => x.ProfileViews).HasColumnType("int").HasDefaultValue(0);
        builder.Property(x => x.ListingOpens).HasColumnType("int").HasDefaultValue(0);

        builder.HasOne(x => x.Partner).WithMany(x => x.PartnerDailyStats).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_daily_stats_partner_id");
    }
}
