using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

public sealed class EventPackageConfiguration : IEntityTypeConfiguration<EventPackage>
{
    public void Configure(EntityTypeBuilder<EventPackage> builder)
    {
        builder.ToTable("event_packages", table =>
            table.HasCheckConstraint("CK_event_packages_price", "price > 0"));
        builder.Property(row => row.Title).HasMaxLength(120);
        builder.Property(row => row.Included).HasMaxLength(2000);
        builder.Property(row => row.Price).HasColumnType("decimal(10,2)");
        builder.Property(row => row.SortOrder).HasDefaultValue((short)0);
        builder.Property(row => row.IsHidden).HasDefaultValue(false);
        builder.HasOne(row => row.Partner).WithMany().HasForeignKey(row => row.PartnerId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_event_packages_partner_id");
    }
}

public sealed class PartnerEventConfiguration : IEntityTypeConfiguration<PartnerEvent>
{
    public void Configure(EntityTypeBuilder<PartnerEvent> builder)
    {
        builder.ToTable("partner_events");
        builder.Property(row => row.Title).HasMaxLength(120);
        builder.Property(row => row.HeldOn).HasColumnType("date");
        builder.Property(row => row.Description).HasMaxLength(2000);
        builder.HasOne(row => row.Partner).WithMany().HasForeignKey(row => row.PartnerId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_events_partner_id");
    }
}

public sealed class EventFeatureConfiguration : IEntityTypeConfiguration<EventFeature>
{
    public void Configure(EntityTypeBuilder<EventFeature> builder)
    {
        builder.ToTable("event_features", table =>
        {
            table.HasCheckConstraint("CK_event_features_price", "price > 0");
            table.HasCheckConstraint("CK_event_features_unit", "unit IN ('per_item', 'per_guest', 'per_event', 'per_hour')");
            table.HasCheckConstraint("CK_event_features_category", "category IN ('furniture', 'decoration', 'flowers', 'balloons', 'lighting', 'sound', 'photography', 'catering', 'entertainment', 'staff', 'delivery', 'other')");
            table.HasCheckConstraint("CK_event_features_available", "available IS NULL OR available >= 0");
        });
        builder.Property(row => row.Name).HasMaxLength(120);
        builder.Property(row => row.Price).HasColumnType("decimal(10,2)");
        builder.Property(row => row.Unit).HasColumnType("varchar(20)");
        builder.Property(row => row.Category).HasColumnType("varchar(20)").HasDefaultValue("other");
        builder.Property(row => row.Description).HasMaxLength(500);
        builder.Property(row => row.ImageUrl).HasColumnType("varchar(300)");
        builder.Property(row => row.AlwaysIncluded).HasDefaultValue(false);
        builder.Property(row => row.IsHidden).HasDefaultValue(false);
        builder.HasOne(row => row.Partner).WithMany().HasForeignKey(row => row.PartnerId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_event_features_partner_id");
    }
}

public sealed class EventSettingsConfiguration : IEntityTypeConfiguration<EventSettings>
{
    public void Configure(EntityTypeBuilder<EventSettings> builder)
    {
        builder.ToTable("event_settings", table =>
        {
            table.HasCheckConstraint("CK_event_settings_events_per_day", "events_per_day BETWEEN 1 AND 20");
            table.HasCheckConstraint("CK_event_settings_offer_days", "offer_days BETWEEN 1 AND 60");
            table.HasCheckConstraint("CK_event_settings_minimum_order", "minimum_order IS NULL OR minimum_order > 0");
        });
        builder.HasKey(row => row.PartnerId);
        builder.Property(row => row.PartnerId).ValueGeneratedNever();
        builder.Property(row => row.MinimumOrder).HasColumnType("decimal(10,2)");
        builder.Property(row => row.CancellationPolicy).HasMaxLength(1000);
        builder.HasOne(row => row.Partner).WithOne().HasForeignKey<EventSettings>(row => row.PartnerId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_event_settings_partner_id");
    }
}

public sealed class EventStudioConfiguration : IEntityTypeConfiguration<EventStudio>
{
    public void Configure(EntityTypeBuilder<EventStudio> builder)
    {
        builder.ToTable("event_studios", table =>
            table.HasCheckConstraint("CK_event_studios_turn", "turn IN ('customer', 'organiser')"));
        builder.HasKey(row => row.RequestId);
        builder.Property(row => row.RequestId).ValueGeneratedNever();
        builder.Property(row => row.Turn).HasColumnType("varchar(20)");
        builder.Property(row => row.TurnSince).HasColumnType("datetime2(0)");
        builder.Property(row => row.Draft).HasColumnType("nvarchar(max)");
        builder.Property(row => row.DraftAt).HasColumnType("datetime2(0)");
        builder.Property(row => row.OpenedAt).HasColumnType("datetime2(0)");
        builder.HasOne(row => row.Request).WithOne(row => row.Studio).HasForeignKey<EventStudio>(row => row.RequestId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_event_studios_request_id");
    }
}

public sealed class EventProposalConfiguration : IEntityTypeConfiguration<EventProposal>
{
    public void Configure(EntityTypeBuilder<EventProposal> builder)
    {
        builder.ToTable("event_proposals", table =>
        {
            table.HasCheckConstraint("CK_event_proposals_side", "side IN ('customer', 'organiser')");
            table.HasCheckConstraint("CK_event_proposals_values", "version >= 1 AND total > 0 AND (extra_accepted IS NULL OR extra_accepted > 0)");
        });
        builder.Property(row => row.Side).HasColumnType("varchar(20)");
        builder.Property(row => row.Total).HasColumnType("decimal(10,2)");
        builder.Property(row => row.Note).HasMaxLength(500);
        builder.Property(row => row.CancellationPolicy).HasMaxLength(1000);
        builder.Property(row => row.CreatedAt).HasColumnType("datetime2(0)");
        builder.Property(row => row.OrganiserApprovedAt).HasColumnType("datetime2(0)");
        builder.Property(row => row.CustomerApprovedAt).HasColumnType("datetime2(0)");
        builder.Property(row => row.ValidUntil).HasColumnType("datetime2(0)");
        builder.Property(row => row.ExtraAccepted).HasColumnType("decimal(10,2)");
        builder.HasIndex(row => new { row.RequestId, row.Version }).IsUnique().HasDatabaseName("UQ_event_proposals_request_id_version");
        builder.HasOne(row => row.Request).WithMany(row => row.Proposals).HasForeignKey(row => row.RequestId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_event_proposals_request_id");
        builder.HasOne(row => row.Author).WithMany().HasForeignKey(row => row.AuthorId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_event_proposals_author_id");
    }
}
