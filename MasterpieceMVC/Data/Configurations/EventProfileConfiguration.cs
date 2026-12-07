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
            table.HasCheckConstraint("CK_event_features_unit", "unit IN ('per_event', 'per_guest')");
        });
        builder.Property(row => row.Name).HasMaxLength(120);
        builder.Property(row => row.Price).HasColumnType("decimal(10,2)");
        builder.Property(row => row.Unit).HasColumnType("varchar(20)");
        builder.Property(row => row.IsHidden).HasDefaultValue(false);
        builder.HasOne(row => row.Partner).WithMany().HasForeignKey(row => row.PartnerId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_event_features_partner_id");
    }
}