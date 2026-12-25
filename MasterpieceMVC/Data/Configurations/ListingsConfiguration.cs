using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

/// <summary>Database rules for listings.</summary>
public class ListingConfiguration : IEntityTypeConfiguration<Listing>
{
    public void Configure(EntityTypeBuilder<Listing> builder)
    {
        builder.ToTable("listings", table =>
        {
            table.HasCheckConstraint("CK_listings_kind", "[kind] IN ('menu_item', 'activity', 'offer', 'guide_place', 'tour', 'service')");
            table.HasCheckConstraint("CK_listings_moderation", "[moderation] IN ('visible', 'hidden')");
            table.HasCheckConstraint("CK_listings_reason", "moderation = 'visible' OR hidden_reason IS NOT NULL");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.Kind).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Moderation).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("visible");
        builder.Property(x => x.HiddenReason).HasMaxLength(1500).HasColumnType("nvarchar(1500)");
        builder.Property(x => x.ModeratedBy).HasColumnType("int");
        builder.Property(x => x.ReviewRequestedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Partner).WithMany(x => x.Listings).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_listings_partner_id");
        builder.HasOne(x => x.ModeratedByUser).WithMany().HasForeignKey(x => x.ModeratedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_listings_moderated_by");

        builder.HasAlternateKey(x => new { x.Id, x.PartnerId }).HasName("UQ_listings_id_partner_id");
        builder.HasIndex(x => new { x.PartnerId, x.Kind }).HasDatabaseName("IX_listings_partner_id_kind");
    }
}

/// <summary>Database rules for listing_tags.</summary>
public class ListingTagConfiguration : IEntityTypeConfiguration<ListingTag>
{
    public void Configure(EntityTypeBuilder<ListingTag> builder)
    {
        builder.ToTable("listing_tags");
        builder.HasKey(x => new { x.ListingId, x.TagId });

        builder.Property(x => x.ListingId).HasColumnType("int");
        builder.Property(x => x.TagId).HasColumnType("int");

        builder.HasOne(x => x.Listing).WithMany(x => x.ListingTags).HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_listing_tags_listing_id");
        builder.HasOne(x => x.Tag).WithMany().HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_listing_tags_tag_id");
    }
}

/// <summary>Database rules for menu_categories.</summary>
public class MenuCategoryConfiguration : IEntityTypeConfiguration<MenuCategory>
{
    public void Configure(EntityTypeBuilder<MenuCategory> builder)
    {
        builder.ToTable("menu_categories");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.Name).HasMaxLength(60).HasColumnType("nvarchar(60)");
        builder.Property(x => x.SortOrder).HasColumnType("smallint").HasDefaultValue((short)0);

        builder.HasOne(x => x.Partner).WithMany(x => x.MenuCategories).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_menu_categories_partner_id");

        builder.HasIndex(x => new { x.PartnerId, x.Name }).IsUnique().HasDatabaseName("UQ_menu_categories_partner_id_name");
        builder.HasAlternateKey(x => new { x.Id, x.PartnerId }).HasName("UQ_menu_categories_id_partner_id");
    }
}

/// <summary>Database rules for menu_items.</summary>
public class MenuItemConfiguration : IEntityTypeConfiguration<MenuItem>
{
    public void Configure(EntityTypeBuilder<MenuItem> builder)
    {
        builder.ToTable("menu_items", table =>
        {
            table.HasCheckConstraint("CK_menu_items_price", "price > 0");
        });
        builder.HasKey(x => x.ListingId);

        builder.Property(x => x.ListingId).HasColumnType("int").ValueGeneratedNever();
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.CategoryId).HasColumnType("int");
        builder.Property(x => x.Name).HasMaxLength(120).HasColumnType("nvarchar(120)");
        builder.Property(x => x.Description).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.Price).HasColumnType("decimal(10,2)");
        builder.Property(x => x.PhotoUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.IsPopular).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.IsSoldOut).HasColumnType("bit").HasDefaultValue(false);

        builder.HasOne(x => x.Listing).WithOne(x => x.MenuItem).HasForeignKey<MenuItem>(x => x.ListingId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_menu_items_listing_id");
        builder.HasOne(x => x.Partner).WithMany(x => x.MenuItems).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_menu_items_partner_id");
        builder.HasOne(x => x.Category).WithMany(x => x.MenuItems).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_menu_items_category_id");
        builder.HasOne<Listing>().WithOne().HasForeignKey<MenuItem>(x => new { x.ListingId, x.PartnerId }).HasPrincipalKey<Listing>(x => new { x.Id, x.PartnerId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_menu_items_listing_id_partner_id");
        builder.HasOne<MenuCategory>().WithMany().HasForeignKey(x => new { x.CategoryId, x.PartnerId }).HasPrincipalKey(x => new { x.Id, x.PartnerId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_menu_items_category_id_partner_id");

        builder.HasAlternateKey(x => new { x.ListingId, x.PartnerId }).HasName("UQ_menu_items_listing_id_partner_id");
    }
}

/// <summary>Database rules for activities.</summary>
public class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.ToTable("activities", table =>
        {
            table.HasCheckConstraint("CK_activities_visit_mode", "[visit_mode] IN ('walk_in', 'ask_first', 'scheduled')");
            table.HasCheckConstraint("CK_activities_status", "[status] IN ('active', 'paused')");
            table.HasCheckConstraint("CK_activities_values", "price >= 0 AND duration_minutes > 0 AND min_group >= 1 AND max_group >= min_group");
        });
        builder.HasKey(x => x.ListingId);

        builder.Property(x => x.ListingId).HasColumnType("int").ValueGeneratedNever();
        builder.Property(x => x.Name).HasMaxLength(120).HasColumnType("nvarchar(120)");
        builder.Property(x => x.Category).HasMaxLength(80).HasColumnType("nvarchar(80)");
        builder.Property(x => x.Description).HasMaxLength(1000).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.Price).HasColumnType("decimal(10,2)");
        builder.Property(x => x.DurationMinutes).HasColumnType("smallint");
        builder.Property(x => x.MinGroup).HasColumnType("smallint");
        builder.Property(x => x.MaxGroup).HasColumnType("smallint");
        builder.Property(x => x.MinAge).HasColumnType("tinyint").HasDefaultValue((byte)0);
        builder.Property(x => x.VisitMode).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("ask_first");
        builder.Property(x => x.PhotoUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("active");

        builder.HasOne(x => x.Listing).WithOne(x => x.Activity).HasForeignKey<Activity>(x => x.ListingId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_activities_listing_id");
    }
}

/// <summary>Database rules for activity_sessions.</summary>
public class ActivitySessionConfiguration : IEntityTypeConfiguration<ActivitySession>
{
    public void Configure(EntityTypeBuilder<ActivitySession> builder)
    {
        builder.ToTable("activity_sessions", table =>
        {
            table.HasCheckConstraint("CK_activity_sessions_status", "[status] IN ('open', 'cancelled')");
            table.HasCheckConstraint("CK_activity_sessions_seats", "capacity >= 1 AND seats_booked BETWEEN 0 AND capacity");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.ActivityId).HasColumnType("int");
        builder.Property(x => x.SessionDate).HasColumnType("date");
        builder.Property(x => x.StartTime).HasColumnType("time(0)");
        builder.Property(x => x.Capacity).HasColumnType("smallint");
        builder.Property(x => x.SeatsBooked).HasColumnType("smallint").HasDefaultValue((short)0);
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("open");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.Property(x => x.CancelledAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CancelReason).HasMaxLength(500);

        builder.HasOne(x => x.Activity).WithMany(x => x.ActivitySessions).HasForeignKey(x => x.ActivityId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_activity_sessions_activity_id");
        builder.HasOne(x => x.ReplacementSession).WithMany().HasForeignKey(x => x.ReplacementSessionId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_activity_sessions_replacement_session_id");

        builder.HasIndex(x => new { x.ActivityId, x.SessionDate, x.StartTime }).HasDatabaseName("IX_activity_sessions_activity_id_session_date_start_time");
    }
}

/// <summary>Database rules for group_offers.</summary>
public class GroupOfferConfiguration : IEntityTypeConfiguration<GroupOffer>
{
    public void Configure(EntityTypeBuilder<GroupOffer> builder)
    {
        builder.ToTable("group_offers", table =>
        {
            table.HasCheckConstraint("CK_group_offers_percent", "percent_off BETWEEN 1 AND 100");
            table.HasCheckConstraint("CK_group_offers_dates", "ends_on >= starts_on");
            table.HasCheckConstraint("CK_group_offers_days", "days BETWEEN 1 AND 127");
            table.HasCheckConstraint("CK_group_offers_times", "(from_time IS NULL AND to_time IS NULL) OR (from_time IS NOT NULL AND to_time IS NOT NULL AND from_time <> to_time)");
            table.HasCheckConstraint("CK_group_offers_min_group", "min_group IS NULL OR min_group >= 1");
        });
        builder.HasKey(x => x.ListingId);

        builder.Property(x => x.ListingId).HasColumnType("int").ValueGeneratedNever();
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.MenuItemId).HasColumnType("int");
        builder.Property(x => x.Title).HasMaxLength(120).HasColumnType("nvarchar(120)");
        builder.Property(x => x.Description).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.PercentOff).HasColumnType("tinyint");
        builder.Property(x => x.MinGroup).HasColumnType("smallint");
        builder.Property(x => x.Days).HasColumnType("tinyint").HasDefaultValue((byte)127);
        builder.Property(x => x.FromTime).HasColumnType("time(0)");
        builder.Property(x => x.ToTime).HasColumnType("time(0)");
        builder.Property(x => x.TermsChecked).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.StartsOn).HasColumnType("date");
        builder.Property(x => x.EndsOn).HasColumnType("date");
        builder.Property(x => x.EndedAt).HasColumnType("datetime2(0)");

        builder.HasOne(x => x.Listing).WithOne(x => x.GroupOffer).HasForeignKey<GroupOffer>(x => x.ListingId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_group_offers_listing_id");
        builder.HasOne(x => x.Partner).WithMany(x => x.GroupOffers).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_group_offers_partner_id");
        builder.HasOne(x => x.MenuItem).WithMany(x => x.GroupOffers).HasForeignKey(x => x.MenuItemId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_group_offers_menu_item_id");
        builder.HasOne<Listing>().WithMany().HasForeignKey(x => new { x.ListingId, x.PartnerId }).HasPrincipalKey(x => new { x.Id, x.PartnerId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_group_offers_listing_id_partner_id");
        builder.HasOne<MenuItem>().WithMany().HasForeignKey(x => new { x.MenuItemId, x.PartnerId }).HasPrincipalKey(x => new { x.ListingId, x.PartnerId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_group_offers_menu_item_id_partner_id");
    }
}

/// <summary>Database rules for guide_places.</summary>
public class GuidePlaceConfiguration : IEntityTypeConfiguration<GuidePlace>
{
    public void Configure(EntityTypeBuilder<GuidePlace> builder)
    {
        builder.ToTable("guide_places", table =>
        {
            table.HasCheckConstraint("CK_guide_places_rate_unit", "[rate_unit] IN ('hour', 'session', 'group')");
            table.HasCheckConstraint("CK_guide_places_values", "rate > 0 AND duration_hours > 0");
        });
        builder.HasKey(x => x.ListingId);

        builder.Property(x => x.ListingId).HasColumnType("int").ValueGeneratedNever();
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.PlaceId).HasColumnType("int");
        builder.Property(x => x.Rate).HasColumnType("decimal(10,2)");
        builder.Property(x => x.RateUnit).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("session");
        builder.Property(x => x.DurationHours).HasColumnType("decimal(4,1)");
        builder.Property(x => x.Notes).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.OfferText).HasMaxLength(200).HasColumnType("nvarchar(200)");

        builder.HasOne(x => x.Listing).WithOne(x => x.GuidePlace).HasForeignKey<GuidePlace>(x => x.ListingId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_guide_places_listing_id");
        builder.HasOne(x => x.Partner).WithMany(x => x.GuidePlaces).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_guide_places_partner_id");
        builder.HasOne(x => x.Place).WithMany(x => x.GuidePlaces).HasForeignKey(x => x.PlaceId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_guide_places_place_id");
        builder.HasOne<Listing>().WithMany().HasForeignKey(x => new { x.ListingId, x.PartnerId }).HasPrincipalKey(x => new { x.Id, x.PartnerId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_guide_places_listing_id_partner_id");

        builder.HasIndex(x => new { x.PartnerId, x.PlaceId }).IsUnique().HasDatabaseName("UQ_guide_places_partner_id_place_id");
    }
}

/// <summary>Database rules for tour_packages.</summary>
public class TourPackageConfiguration : IEntityTypeConfiguration<TourPackage>
{
    public void Configure(EntityTypeBuilder<TourPackage> builder)
    {
        builder.ToTable("tour_packages", table =>
        {
            table.HasCheckConstraint("CK_tour_packages_values", "duration_minutes BETWEEN 30 AND 840 AND min_group >= 1 AND max_group >= min_group");
            table.HasCheckConstraint("CK_tour_packages_price", "group_price >= 0 AND person_price >= 0 AND group_price + person_price > 0");
            table.HasCheckConstraint("CK_tour_packages_transport", "[transport] IN ('included', 'own', 'unknown')");
            table.HasCheckConstraint("CK_tour_packages_status", "[status] IN ('active', 'paused')");
        });
        builder.HasKey(x => x.ListingId);

        builder.Property(x => x.ListingId).HasColumnType("int").ValueGeneratedNever();
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.Name).HasMaxLength(120).HasColumnType("nvarchar(120)");
        builder.Property(x => x.Summary).HasMaxLength(1000).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.DurationMinutes).HasColumnType("smallint");
        builder.Property(x => x.FixedDates).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.GroupPrice).HasColumnType("decimal(10,2)").HasDefaultValue(0m);
        builder.Property(x => x.PersonPrice).HasColumnType("decimal(10,2)").HasDefaultValue(0m);
        builder.Property(x => x.EntryIncluded).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.MinGroup).HasColumnType("smallint");
        builder.Property(x => x.MaxGroup).HasColumnType("smallint");
        builder.Property(x => x.MeetingPoint).HasMaxLength(200).HasColumnType("nvarchar(200)");
        builder.Property(x => x.Transport).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("unknown");
        builder.Property(x => x.Included).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.NotIncluded).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.PhotoUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("active");

        builder.HasOne(x => x.Listing).WithOne(x => x.Tour).HasForeignKey<TourPackage>(x => x.ListingId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_tour_packages_listing_id");
        builder.HasOne(x => x.Partner).WithMany(x => x.Tours).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_tour_packages_partner_id");
        builder.HasOne<Listing>().WithMany().HasForeignKey(x => new { x.ListingId, x.PartnerId }).HasPrincipalKey(x => new { x.Id, x.PartnerId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_tour_packages_listing_id_partner_id");
    }
}

/// <summary>Database rules for tour_stops.</summary>
public class TourStopConfiguration : IEntityTypeConfiguration<TourStop>
{
    public void Configure(EntityTypeBuilder<TourStop> builder)
    {
        builder.ToTable("tour_stops");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Position).HasColumnType("tinyint");
        builder.Property(x => x.Note).HasMaxLength(300).HasColumnType("nvarchar(300)");
        builder.HasOne(x => x.Tour).WithMany(x => x.Stops).HasForeignKey(x => x.TourId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_tour_stops_tour_id");
        builder.HasOne(x => x.Place).WithMany().HasForeignKey(x => x.PlaceId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_tour_stops_place_id");
        builder.HasIndex(x => new { x.TourId, x.PlaceId }).IsUnique().HasDatabaseName("UQ_tour_stops_tour_id_place_id");
    }
}

/// <summary>Database rules for tour_departures.</summary>
public class TourDepartureConfiguration : IEntityTypeConfiguration<TourDeparture>
{
    public void Configure(EntityTypeBuilder<TourDeparture> builder)
    {
        builder.ToTable("tour_departures", table =>
        {
            table.HasCheckConstraint("CK_tour_departures_status", "[status] IN ('open', 'cancelled')");
            table.HasCheckConstraint("CK_tour_departures_seats", "seats >= 1 AND other_seats BETWEEN 0 AND seats");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StartsOn).HasColumnType("date");
        builder.Property(x => x.StartTime).HasColumnType("time(0)");
        builder.Property(x => x.Seats).HasColumnType("smallint");
        builder.Property(x => x.OtherSeats).HasColumnType("smallint").HasDefaultValue((short)0);
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("open");
        builder.Property(x => x.CancelledAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CancelReason).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.HasOne(x => x.Tour).WithMany(x => x.Departures).HasForeignKey(x => x.TourId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_tour_departures_tour_id");
        builder.HasIndex(x => new { x.TourId, x.StartsOn, x.StartTime }).IsUnique().HasFilter("[status] = 'open'").HasDatabaseName("UX_tour_departures_one_open");
    }
}

/// <summary>Database rules for partner_services.</summary>
public class PartnerServiceConfiguration : IEntityTypeConfiguration<PartnerService>
{
    public void Configure(EntityTypeBuilder<PartnerService> builder)
    {
        builder.ToTable("partner_services");
        builder.HasKey(x => x.ListingId);

        builder.Property(x => x.ListingId).HasColumnType("int").ValueGeneratedNever();
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.CoverageArea).HasMaxLength(300).HasColumnType("nvarchar(300)");
        builder.Property(x => x.Scope).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.Pricing).HasMaxLength(300).HasColumnType("nvarchar(300)");
        builder.Property(x => x.Availability).HasMaxLength(300).HasColumnType("nvarchar(300)");
        builder.Property(x => x.IsActive).HasColumnType("bit").HasDefaultValue(true);

        builder.HasOne(x => x.Listing).WithOne(x => x.PartnerService).HasForeignKey<PartnerService>(x => x.ListingId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_services_listing_id");
        builder.HasOne(x => x.Partner).WithOne(x => x.PartnerService).HasForeignKey<PartnerService>(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_services_partner_id");
        builder.HasOne<Listing>().WithMany().HasForeignKey(x => new { x.ListingId, x.PartnerId }).HasPrincipalKey(x => new { x.Id, x.PartnerId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_services_listing_id_partner_id");
    }
}

/// <summary>Database rules for promotions.</summary>
public class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("promotions", table =>
        {
            table.HasCheckConstraint("CK_promotions_placement", "[placement] IN ('group_plans', 'home_spotlight')");
            table.HasCheckConstraint("CK_promotions_status", "[status] IN ('pending', 'approved', 'rejected', 'ended')");
            table.HasCheckConstraint("CK_promotions_days", "days IN (7, 14, 30) AND price >= 0");
            table.HasCheckConstraint("CK_promotions_reason", "status NOT IN ('rejected', 'ended') OR reason IS NOT NULL");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.ListingId).HasColumnType("int");
        builder.Property(x => x.Days).HasColumnType("smallint");
        builder.Property(x => x.Placement).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Price).HasColumnType("decimal(10,2)");
        builder.Property(x => x.Note).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("pending");
        builder.Property(x => x.Reason).HasMaxLength(1500).HasColumnType("nvarchar(1500)");
        builder.Property(x => x.ReviewedBy).HasColumnType("int");
        builder.Property(x => x.StartsAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.EndsAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Listing).WithMany(x => x.Promotions).HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_promotions_listing_id");
        builder.HasOne(x => x.ReviewedByUser).WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_promotions_reviewed_by");

        builder.HasIndex(x => x.ListingId, "UX_promotions_one_live").IsUnique().HasFilter("status IN ('pending', 'approved')");
        // The filtered index above does not cover every row, so this lookup needs its own.
        builder.HasIndex(x => x.ListingId).HasDatabaseName("IX_promotions_listing_id");
    }
}
