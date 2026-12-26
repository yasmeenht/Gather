using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

/// <summary>Database rules for partner_requests.</summary>
public class PartnerRequestConfiguration : IEntityTypeConfiguration<PartnerRequest>
{
    public void Configure(EntityTypeBuilder<PartnerRequest> builder)
    {
        builder.ToTable("partner_requests", table =>
        {
            table.HasCheckConstraint("CK_partner_requests_intent", "[intent] IN ('reservation', 'brief')");
            table.HasCheckConstraint("CK_partner_requests_status", "[status] IN ('new', 'in_progress', 'confirmed', 'declined', 'withdrawn', 'cancelled', 'expired', 'closed')");
            table.HasCheckConstraint("CK_partner_requests_values", "group_size >= 1 AND total_budget > 0");
            table.HasCheckConstraint("CK_partner_requests_offer", "(offer_total IS NULL AND offer_includes IS NULL AND offer_date IS NULL AND offered_at IS NULL) OR (offer_total > 0 AND offer_total IS NOT NULL AND offer_includes IS NOT NULL AND offer_date IS NOT NULL AND offered_at IS NOT NULL)");
            table.HasCheckConstraint("CK_partner_requests_brief_first", "intent <> 'brief' OR status <> 'confirmed'");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.RoomId).HasColumnType("int");
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.RequestedBy).HasColumnType("int");
        builder.Property(x => x.Intent).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("reservation");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("new");
        builder.Property(x => x.RequestedDate).HasColumnType("date");
        builder.Property(x => x.RequestedTime).HasColumnType("time(0)");
        builder.Property(x => x.GroupSize).HasColumnType("smallint");
        builder.Property(x => x.TotalBudget).HasColumnType("decimal(10,2)");
        builder.Property(x => x.SessionId).HasColumnType("int");
        builder.Property(x => x.GuidePlaceId).HasColumnType("int");
        builder.Property(x => x.LanguageId).HasColumnType("int");
        builder.Property(x => x.Note).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.VisitMinutes).HasColumnType("smallint");
        builder.Property(x => x.UnitPrice).HasColumnType("decimal(10,2)");
        builder.Property(x => x.DiscountTitle).HasMaxLength(120).HasColumnType("nvarchar(120)");
        builder.Property(x => x.DiscountPercent).HasColumnType("tinyint");
        builder.Property(x => x.OfferTotal).HasColumnType("decimal(10,2)");
        builder.Property(x => x.OfferIncludes).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.OfferDate).HasColumnType("date");
        builder.Property(x => x.OfferedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.OfferVersion).HasColumnType("int");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Room).WithMany(x => x.PartnerRequests).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_requests_room_id");
        builder.HasOne(x => x.Partner).WithMany(x => x.PartnerRequests).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_requests_partner_id");
        builder.HasOne(x => x.RequestedByUser).WithMany().HasForeignKey(x => x.RequestedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_requests_requested_by");
        builder.HasOne(x => x.Session).WithMany(x => x.PartnerRequests).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_requests_session_id");
        builder.HasOne(x => x.Tour).WithMany().HasForeignKey(x => x.TourId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_requests_tour_id");
        builder.HasOne(x => x.Departure).WithMany().HasForeignKey(x => x.DepartureId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_requests_departure_id");
        builder.HasOne(x => x.GuidePlace).WithMany(x => x.PartnerRequests).HasForeignKey(x => x.GuidePlaceId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_requests_guide_place_id");
        builder.HasOne(x => x.Language).WithMany().HasForeignKey(x => x.LanguageId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_partner_requests_language_id");

        builder.HasAlternateKey(x => new { x.Id, x.RoomId }).HasName("UQ_partner_requests_id_room_id");
        builder.HasIndex(x => new { x.RoomId, x.PartnerId }, "UX_partner_requests_one_live").IsUnique().HasFilter("status IN ('new', 'in_progress', 'confirmed')");
        builder.HasIndex(x => new { x.PartnerId, x.Status }).HasDatabaseName("IX_partner_requests_partner_id_status");
        // The filtered index above does not cover every row, so this lookup needs its own.
        builder.HasIndex(x => x.RoomId).HasDatabaseName("IX_partner_requests_room_id");
    }
}

/// <summary>Database rules for request_events.</summary>
public class RequestEventConfiguration : IEntityTypeConfiguration<RequestEvent>
{
    public void Configure(EntityTypeBuilder<RequestEvent> builder)
    {
        const string statuses = "('new', 'in_progress', 'confirmed', 'declined', 'withdrawn', 'cancelled', 'expired', 'closed')";
        builder.ToTable("request_events", table =>
        {
            table.HasCheckConstraint("CK_request_events_kind", "[kind] IN ('created', 'status', 'offer', 'imported', 'opened', 'approved', 'taken_back')");
            table.HasCheckConstraint("CK_request_events_side", "[side] IN ('group', 'partner', 'system')");
            table.HasCheckConstraint("CK_request_events_status",
                $"to_status IN {statuses} AND (from_status IS NULL OR from_status IN {statuses})");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Kind).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.FromStatus).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.ToStatus).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Side).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Reason).HasMaxLength(1000).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Request).WithMany(x => x.Events).HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_request_events_request_id");
        builder.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_request_events_actor_id");

        builder.HasIndex(x => new { x.RequestId, x.CreatedAt }).HasDatabaseName("IX_request_events_request_id_created_at");
    }
}

/// <summary>Database rules for request_messages.</summary>
public class RequestMessageConfiguration : IEntityTypeConfiguration<RequestMessage>
{
    public void Configure(EntityTypeBuilder<RequestMessage> builder)
    {
        builder.ToTable("request_messages", table =>
        {
            table.HasCheckConstraint("CK_request_messages_side", "[side] IN ('group', 'partner')");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.RequestId).HasColumnType("int");
        builder.Property(x => x.SenderId).HasColumnType("int");
        builder.Property(x => x.Side).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Body).HasMaxLength(1500).HasColumnType("nvarchar(1500)");
        builder.Property(x => x.OfferVersion).HasColumnType("int");
        builder.Property(x => x.ReadAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Request).WithMany(x => x.RequestMessages).HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_request_messages_request_id");
        builder.HasOne(x => x.Sender).WithMany().HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_request_messages_sender_id");

        builder.HasIndex(x => new { x.RequestId, x.CreatedAt }).HasDatabaseName("IX_request_messages_request_id_created_at");
    }
}

/// <summary>Database rules for session_bookings.</summary>
public class SessionBookingConfiguration : IEntityTypeConfiguration<SessionBooking>
{
    public void Configure(EntityTypeBuilder<SessionBooking> builder)
    {
        builder.ToTable("session_bookings", table =>
        {
            table.HasCheckConstraint("CK_session_bookings_seats", "seats >= 1");
            table.HasCheckConstraint("CK_session_bookings_who", "request_id IS NOT NULL OR guest_name IS NOT NULL");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.SessionId).HasColumnType("int");
        builder.Property(x => x.RequestId).HasColumnType("int");
        builder.Property(x => x.GuestName).HasMaxLength(100).HasColumnType("nvarchar(100)");
        builder.Property(x => x.Seats).HasColumnType("smallint");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.ReleasedAt).HasColumnType("datetime2(0)");

        builder.HasOne(x => x.Session).WithMany(x => x.SessionBookings).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_session_bookings_session_id");
        builder.HasOne(x => x.Request).WithOne(x => x.SessionBooking).HasForeignKey<SessionBooking>(x => x.RequestId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_session_bookings_request_id");
    }
}
