using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

public sealed class OfferItemConfiguration : IEntityTypeConfiguration<OfferItem>
{
    public void Configure(EntityTypeBuilder<OfferItem> builder)
    {
        builder.ToTable("offer_items", table =>
        {
            table.HasCheckConstraint("CK_offer_items_kind", "[kind] IN ('package', 'feature')");
            table.HasCheckConstraint("CK_offer_items_unit", "[unit] IN ('per_item', 'per_guest', 'per_event', 'per_hour')");
            table.HasCheckConstraint("CK_offer_items_values", "[version] >= 1 AND [unit_price] > 0 AND [quantity] >= 1");
        });
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Kind).HasColumnType("varchar(20)").HasMaxLength(20);
        builder.Property(row => row.Label).HasMaxLength(120);
        builder.Property(row => row.UnitPrice).HasPrecision(10, 2);
        builder.Property(row => row.Unit).HasColumnType("varchar(20)").HasMaxLength(20);
        builder.Property(row => row.Note).HasMaxLength(200);
        builder.Property(row => row.LineTotal).HasPrecision(10, 2);
        builder.HasOne(row => row.Request).WithMany(row => row.OfferItems).HasForeignKey(row => row.RequestId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_offer_items_request_id");
        builder.HasIndex(row => new { row.RequestId, row.Version }).HasDatabaseName("IX_offer_items_request_id_version");
    }
}
