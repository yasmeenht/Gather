using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

/// <summary>Database rules for places.</summary>
public class PlaceConfiguration : IEntityTypeConfiguration<Place>
{
    public void Configure(EntityTypeBuilder<Place> builder)
    {
        builder.ToTable("places", table =>
        {
            table.HasCheckConstraint("CK_places_kind", "[kind] IN ('destination', 'venue')");
            table.HasCheckConstraint("CK_places_town_section", "[town_section] IN ('local_favorites', 'things_to_do', 'cultural_spots', 'meeting_places')");
            table.HasCheckConstraint("CK_places_status", "[status] IN ('review', 'live', 'hidden')");
            table.HasCheckConstraint("CK_places_rating", "rating BETWEEN 0 AND 5");
            table.HasCheckConstraint("CK_places_hours", "(opens_at IS NULL AND closes_at IS NULL) OR (opens_at IS NOT NULL AND closes_at IS NOT NULL AND closes_at > opens_at)");
            table.HasCheckConstraint("CK_places_closed_weekdays", "closed_weekdays <= 126");
            table.HasCheckConstraint("CK_places_pin", "latitude BETWEEN -90 AND 90 AND longitude BETWEEN -180 AND 180");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.Name).HasMaxLength(120).HasColumnType("nvarchar(120)");
        builder.Property(x => x.Kind).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("venue");
        builder.Property(x => x.Category).HasMaxLength(80).HasColumnType("nvarchar(80)");
        builder.Property(x => x.Description).HasMaxLength(1000).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.CityId).HasColumnType("int");
        builder.Property(x => x.Area).HasMaxLength(140).HasColumnType("nvarchar(140)");
        builder.Property(x => x.MandatoryFeePerPerson).HasPrecision(10, 2).HasDefaultValue(0m);
        builder.Property(x => x.Latitude).HasColumnType("decimal(9,6)");
        builder.Property(x => x.Longitude).HasColumnType("decimal(9,6)");
        builder.Property(x => x.PriceLabel).HasMaxLength(60).HasColumnType("nvarchar(60)");
        builder.Property(x => x.PriceFrom).HasColumnType("decimal(10,2)");
        builder.Property(x => x.OpensAt).HasColumnType("time(0)");
        builder.Property(x => x.ClosesAt).HasColumnType("time(0)");
        builder.Property(x => x.ClosedWeekdays).HasColumnType("tinyint").HasDefaultValue((byte)0);
        builder.Property(x => x.WebsiteUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.ReservationUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.Notes).HasMaxLength(1000).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.Rating).HasColumnType("decimal(2,1)");
        builder.Property(x => x.RatingCount).HasColumnType("int");
        builder.Property(x => x.TownSection).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("review");
        builder.Property(x => x.AddedBy).HasColumnType("int");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_places_city_id");
        builder.HasOne(x => x.AddedByUser).WithMany().HasForeignKey(x => x.AddedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_places_added_by");

        builder.HasIndex(x => new { x.Status, x.Kind }).HasDatabaseName("IX_places_status_kind");
    }
}

/// <summary>Database rules for gallery_photos.</summary>
public class GalleryPhotoConfiguration : IEntityTypeConfiguration<GalleryPhoto>
{
    public void Configure(EntityTypeBuilder<GalleryPhoto> builder)
    {
        builder.ToTable("gallery_photos", table =>
        {
            table.HasCheckConstraint("CK_gallery_photos_one_owner",
                "(CASE WHEN place_id IS NULL THEN 0 ELSE 1 END + CASE WHEN partner_id IS NULL THEN 0 ELSE 1 END " +
                "+ CASE WHEN partner_event_id IS NULL THEN 0 ELSE 1 END + CASE WHEN event_package_id IS NULL THEN 0 ELSE 1 END) = 1");
            table.HasCheckConstraint("CK_gallery_photos_has_image", "url IS NOT NULL OR scene IS NOT NULL");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.PlaceId).HasColumnType("int");
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.Url).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.Scene).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Palette).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Caption).HasMaxLength(120).HasColumnType("nvarchar(120)");
        builder.Property(x => x.IsCover).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.SortOrder).HasColumnType("smallint").HasDefaultValue((short)0);

        builder.HasOne(x => x.Place).WithMany(x => x.GalleryPhotos).HasForeignKey(x => x.PlaceId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_gallery_photos_place_id");
        builder.HasOne(x => x.Partner).WithMany(x => x.GalleryPhotos).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_gallery_photos_partner_id");

        builder.HasOne(x => x.PartnerEvent).WithMany(x => x.GalleryPhotos).HasForeignKey(x => x.PartnerEventId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_gallery_photos_partner_event_id");
        builder.HasOne(x => x.EventPackage).WithMany(x => x.GalleryPhotos).HasForeignKey(x => x.EventPackageId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_gallery_photos_event_package_id");

        builder.HasIndex(x => x.PlaceId, "UX_gallery_photos_place_cover").IsUnique().HasFilter("is_cover = 1 AND place_id IS NOT NULL");
        builder.HasIndex(x => x.PartnerId, "UX_gallery_photos_partner_cover").IsUnique().HasFilter("is_cover = 1 AND partner_id IS NOT NULL");
        // The filtered index above does not cover every row, so this lookup needs its own.
        builder.HasIndex(x => x.PlaceId).HasDatabaseName("IX_gallery_photos_place_id");
        builder.HasIndex(x => x.PartnerId).HasDatabaseName("IX_gallery_photos_partner_id");
    }
}

/// <summary>Database rules for place_tags.</summary>
public class PlaceTagConfiguration : IEntityTypeConfiguration<PlaceTag>
{
    public void Configure(EntityTypeBuilder<PlaceTag> builder)
    {
        builder.ToTable("place_tags");
        builder.HasKey(x => new { x.PlaceId, x.TagId });

        builder.Property(x => x.PlaceId).HasColumnType("int");
        builder.Property(x => x.TagId).HasColumnType("int");

        builder.HasOne(x => x.Place).WithMany(x => x.PlaceTags).HasForeignKey(x => x.PlaceId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_place_tags_place_id");
        builder.HasOne(x => x.Tag).WithMany().HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_place_tags_tag_id");
    }
}
