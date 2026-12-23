using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

/// <summary>Database rules for users.</summary>
public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("users", table =>
        {
            table.HasCheckConstraint("CK_users_status", "[status] IN ('active', 'inactive', 'suspended')");
            table.HasCheckConstraint("CK_users_status_reason", "status <> 'suspended' OR status_reason IS NOT NULL");
            table.HasCheckConstraint("CK_users_interests_json", "ISJSON(interests) = 1");
        });

        builder.Property(x => x.FullName).HasMaxLength(100).HasColumnType("nvarchar(100)");
        builder.Property(x => x.Handle).HasMaxLength(40).HasColumnType("nvarchar(40)");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("active");
        builder.Property(x => x.StatusReason).HasMaxLength(300).HasColumnType("nvarchar(300)");
        builder.Property(x => x.StatusChangedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CityId).HasColumnType("int");
        builder.Property(x => x.Bio).HasMaxLength(160).HasColumnType("nvarchar(160)");
        builder.Property(x => x.AvatarUrl).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.Interests).HasMaxLength(600).HasColumnType("nvarchar(600)");
        builder.Property(x => x.PushEnabled).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.EmailMyTurn).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.WeeklyDigestOptIn).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.LastDigestWeek).HasColumnType("date");
        builder.Property(x => x.ShowInSuggestions).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.Email).HasMaxLength(254).HasColumnType("nvarchar(254)").IsRequired();
        builder.Property(x => x.UserName).IsRequired();

        builder.HasIndex(x => x.NormalizedEmail).IsUnique();
        builder.HasIndex(x => x.NormalizedUserName).IsUnique().HasDatabaseName("UserNameIndex");

        builder.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_users_city_id");

        builder.HasIndex(x => x.Handle).IsUnique().HasFilter("[handle] IS NOT NULL").HasDatabaseName("UQ_users_handle");
        builder.HasIndex(x => x.Status).HasDatabaseName("IX_users_status");
    }
}

/// <summary>Database rules for notifications.</summary>
public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications", table =>
        {
            table.HasCheckConstraint("CK_notifications_kind", "[kind] IN ('room_invite', 'your_turn', 'nudge', 'vote_open', 'plan_locked', 'offer', 'reply', 'request_status', 'partner_notice')");
            table.HasCheckConstraint("CK_notifications_notice", "kind <> 'partner_notice' OR partner_id IS NOT NULL");
            table.HasCheckConstraint("CK_notifications_nudge", "kind <> 'nudge' OR (room_id IS NOT NULL AND actor_id IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.UserId).HasColumnType("int");
        builder.Property(x => x.ActorId).HasColumnType("int");
        builder.Property(x => x.Kind).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Title).HasMaxLength(140).HasColumnType("nvarchar(140)");
        builder.Property(x => x.Detail).HasMaxLength(1500).HasColumnType("nvarchar(1500)");
        builder.Property(x => x.RoomId).HasColumnType("int");
        builder.Property(x => x.RequestId).HasColumnType("int");
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.ReadAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_notifications_user_id");
        builder.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_notifications_actor_id");
        builder.HasOne(x => x.Room).WithMany(x => x.Notifications).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_notifications_room_id");
        builder.HasOne(x => x.Request).WithMany(x => x.Notifications).HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_notifications_request_id");
        builder.HasOne(x => x.Partner).WithMany(x => x.Notifications).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_notifications_partner_id");

        builder.HasIndex(x => new { x.UserId, x.ReadAt }).HasDatabaseName("IX_notifications_user_id_read_at");
    }
}

/// <summary>Database rules for saved_places.</summary>
public class SavedPlaceConfiguration : IEntityTypeConfiguration<SavedPlace>
{
    public void Configure(EntityTypeBuilder<SavedPlace> builder)
    {
        builder.ToTable("saved_places");
        builder.HasKey(x => new { x.UserId, x.PlaceId });

        builder.Property(x => x.UserId).HasColumnType("int");
        builder.Property(x => x.PlaceId).HasColumnType("int");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_saved_places_user_id");
        builder.HasOne(x => x.Place).WithMany(x => x.SavedPlaces).HasForeignKey(x => x.PlaceId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_saved_places_place_id");
    }
}
