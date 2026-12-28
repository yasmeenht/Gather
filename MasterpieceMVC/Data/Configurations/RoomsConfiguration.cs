using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

/// <summary>Database rules for rooms.</summary>
public class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("rooms", table =>
        {
            table.HasCheckConstraint("CK_rooms_gather_type", "[gather_type] IN ('restaurant', 'activity', 'tourism', 'other')");
            table.HasCheckConstraint("CK_rooms_region", "[region] IN ('north', 'central', 'south')");
            table.HasCheckConstraint("CK_rooms_stage", "[stage] IN ('setup', 'prefs', 'recs', 'vote', 'final', 'done')");
            table.HasCheckConstraint("CK_rooms_moderation", "[moderation] IN ('active', 'suspended')");
            table.HasCheckConstraint("CK_rooms_moderation_reason", "moderation <> 'suspended' OR moderation_reason IS NOT NULL");
            table.HasCheckConstraint("CK_rooms_planning_stage", "[planning_stage] IN ('scratch', 'venue_chosen', 'finishing')");
            table.HasCheckConstraint("CK_rooms_support", "[support] IN ('full', 'venue_setup', 'decorations', 'space_only')");
            table.HasCheckConstraint("CK_rooms_event_brief", "(occasion_id IS NULL AND event_budget IS NULL) OR (gather_type = 'other' AND occasion_id IS NOT NULL AND event_budget IS NOT NULL)");
            table.HasCheckConstraint("CK_rooms_event_time", "event_time IS NULL OR gather_type = 'other'");
            table.HasCheckConstraint("CK_rooms_event_values", "event_budget > 0 AND guest_count BETWEEN 1 AND 1000");
            table.HasCheckConstraint("CK_rooms_meeting", "(meeting_at IS NULL AND meeting_link IS NULL AND meeting_by IS NULL) OR (meeting_at IS NOT NULL AND meeting_by IS NOT NULL AND meeting_link IS NOT NULL AND meeting_link LIKE 'https://%')");
            table.HasCheckConstraint("CK_rooms_dates", "end_date >= start_date");
            table.HasCheckConstraint("CK_rooms_youngest_age", "youngest_age IS NULL OR (gather_type = 'activity' AND youngest_age <= 99)");
            table.HasCheckConstraint("CK_rooms_self_guided", "(self_guided_by IS NULL AND self_guided_at IS NULL) OR (self_guided_by IS NOT NULL AND self_guided_at IS NOT NULL AND gather_type = 'tourism' AND wants_guide = 0)");
            table.HasCheckConstraint("CK_rooms_replaces", "replaces_room_id <> id");
            table.HasCheckConstraint("CK_rooms_done", "stage <> 'done' OR completed_at IS NOT NULL");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.JoinCode).HasMaxLength(16).HasColumnType("varchar(16)");
        builder.Property(x => x.CreatedBy).HasColumnType("int");
        builder.Property(x => x.Name).HasMaxLength(100).HasColumnType("nvarchar(100)");
        builder.Property(x => x.GatherType).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Note).HasMaxLength(1000).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.CoverColor).HasMaxLength(7).HasColumnType("char(7)").HasDefaultValue("#3347FF");
        builder.Property(x => x.CityId).HasColumnType("int");
        builder.Property(x => x.Region).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Area).HasMaxLength(140).HasColumnType("nvarchar(140)");
        builder.Property(x => x.StartDate).HasColumnType("date");
        builder.Property(x => x.EndDate).HasColumnType("date");
        builder.Property(x => x.Stage).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("setup");
        builder.Property(x => x.Moderation).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("active");
        builder.Property(x => x.ModerationReason).HasMaxLength(300).HasColumnType("nvarchar(300)");
        builder.Property(x => x.WantsGuide).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.SelfGuidedBy).HasColumnType("int");
        builder.Property(x => x.SelfGuidedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.YoungestAge).HasColumnType("tinyint");
        builder.Property(x => x.ReplacesRoomId).HasColumnType("int");
        builder.Property(x => x.OccasionId).HasColumnType("int");
        builder.Property(x => x.EventBudget).HasColumnType("decimal(10,2)");
        builder.Property(x => x.GuestCount).HasColumnType("smallint");
        builder.Property(x => x.EventTime).HasColumnType("time(0)");
        builder.Property(x => x.PlanningStage).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Support).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.MeetingAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.MeetingLink).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.MeetingBy).HasColumnType("int");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.CompletedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_rooms_created_by");
        builder.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_rooms_city_id");
        builder.HasOne(x => x.Occasion).WithMany().HasForeignKey(x => x.OccasionId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_rooms_occasion_id");
        builder.HasOne(x => x.MeetingByUser).WithMany().HasForeignKey(x => x.MeetingBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_rooms_meeting_by");

        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SelfGuidedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_rooms_self_guided_by");
        builder.HasOne(x => x.ReplacesRoom).WithMany().HasForeignKey(x => x.ReplacesRoomId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_rooms_replaces_room_id");

        // A cancelled plan is planned again once.
        builder.HasIndex(x => x.ReplacesRoomId).IsUnique().HasFilter("[replaces_room_id] IS NOT NULL").HasDatabaseName("UX_rooms_replaces_room_id");
        builder.HasIndex(x => x.JoinCode).IsUnique().HasDatabaseName("UQ_rooms_join_code");
        builder.HasIndex(x => new { x.Stage, x.Moderation }).HasDatabaseName("IX_rooms_stage_moderation");
    }
}

/// <summary>Database rules for room_members.</summary>
public class RoomMemberConfiguration : IEntityTypeConfiguration<RoomMember>
{
    public void Configure(EntityTypeBuilder<RoomMember> builder)
    {
        builder.ToTable("room_members", table =>
        {
            table.HasCheckConstraint("CK_room_members_role", "[role] IN ('manager', 'member', 'guest')");
            table.HasCheckConstraint("CK_room_members_rsvp", "[rsvp] IN ('going', 'not_going')");
            table.HasCheckConstraint("CK_room_members_status", "[status] IN ('invited', 'joined', 'declined', 'revoked')");
            table.HasCheckConstraint("CK_room_members_who", "user_id IS NOT NULL OR email IS NOT NULL");
            table.HasCheckConstraint("CK_room_members_joined", "status <> 'joined' OR (joined_at IS NOT NULL AND user_id IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.RoomId).HasColumnType("int");
        builder.Property(x => x.UserId).HasColumnType("int");
        builder.Property(x => x.Email).HasMaxLength(254).HasColumnType("nvarchar(254)");
        builder.Property(x => x.Role).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("member");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("invited");
        builder.Property(x => x.InvitedBy).HasColumnType("int");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.JoinedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.Rsvp).HasMaxLength(10).HasColumnType("nvarchar(10)");
        builder.Property(x => x.PinnedAt).HasColumnType("datetime2(0)");

        builder.HasOne(x => x.Room).WithMany(x => x.RoomMembers).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_room_members_room_id");
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_room_members_user_id");
        builder.HasOne(x => x.InvitedByUser).WithMany().HasForeignKey(x => x.InvitedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_room_members_invited_by");

        builder.HasAlternateKey(x => new { x.Id, x.RoomId }).HasName("UQ_room_members_id_room_id");
        builder.HasIndex(x => x.RoomId, "UX_room_members_one_manager").IsUnique().HasFilter("role = 'manager'");
        builder.HasIndex(x => new { x.RoomId, x.UserId }, "UX_room_members_person_once").IsUnique().HasFilter("user_id IS NOT NULL");
        builder.HasIndex(x => new { x.RoomId, x.Email }, "UX_room_members_email_once").IsUnique().HasFilter("email IS NOT NULL");
        builder.HasIndex(x => new { x.UserId, x.Status }).HasDatabaseName("IX_room_members_user_id_status");
        // The filtered index above does not cover every row, so this lookup needs its own.
        builder.HasIndex(x => x.RoomId).HasDatabaseName("IX_room_members_room_id");
    }
}

/// <summary>Database rules for preferences.</summary>
public class PreferenceConfiguration : IEntityTypeConfiguration<Preference>
{
    public void Configure(EntityTypeBuilder<Preference> builder)
    {
        builder.ToTable("preferences", table =>
        {
            table.HasCheckConstraint("CK_preferences_region", "[region] IN ('north', 'central', 'south')");
            table.HasCheckConstraint("CK_preferences_distance_unit", "[distance_unit] IN ('km', 'minutes')");
            table.HasCheckConstraint("CK_preferences_budget", "budget > 0");
            table.HasCheckConstraint("CK_preferences_limits_json", "ISJSON(limits) = 1");
            table.HasCheckConstraint("CK_preferences_wish_focus_json", "ISJSON(wish_focus) = 1");
            table.HasCheckConstraint("CK_preferences_distance", "max_distance > 0");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.MemberId).HasColumnType("int");
        builder.Property(x => x.Budget).HasColumnType("decimal(10,2)");
        builder.Property(x => x.Area).HasMaxLength(80).HasColumnType("nvarchar(80)");
        builder.Property(x => x.Region).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.OriginLatitude).HasPrecision(9, 6);
        builder.Property(x => x.OriginLongitude).HasPrecision(9, 6);
        builder.Property(x => x.MaxDistance).HasColumnType("smallint");
        builder.Property(x => x.DistanceUnit).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("km");
        builder.Property(x => x.Details).HasMaxLength(1500).HasColumnType("nvarchar(1500)");
        builder.Property(x => x.Limits).HasMaxLength(1000).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.NeedsStepFree).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.WishChecked).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.Wishes).HasMaxLength(300).HasColumnType("nvarchar(300)");
        builder.Property(x => x.WishFocus).HasMaxLength(400).HasColumnType("nvarchar(400)");
        builder.Property(x => x.SubmittedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.UpdatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Member).WithOne(x => x.Preference).HasForeignKey<Preference>(x => x.MemberId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_preferences_member_id");
    }
}

/// <summary>Database rules for preference_slots.</summary>
public class PreferenceSlotConfiguration : IEntityTypeConfiguration<PreferenceSlot>
{
    public void Configure(EntityTypeBuilder<PreferenceSlot> builder)
    {
        builder.ToTable("preference_slots", table =>
        {
            table.HasCheckConstraint("CK_preference_slots_hours", "from_hour >= 9 AND to_hour <= 24 AND to_hour > from_hour");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.PreferenceId).HasColumnType("int");
        builder.Property(x => x.AvailableOn).HasColumnType("date");
        builder.Property(x => x.FromHour).HasColumnType("tinyint");
        builder.Property(x => x.ToHour).HasColumnType("tinyint");

        builder.HasOne(x => x.Preference).WithMany(x => x.PreferenceSlots).HasForeignKey(x => x.PreferenceId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_preference_slots_preference_id");

        builder.HasIndex(x => new { x.PreferenceId, x.AvailableOn }).IsUnique().HasDatabaseName("UQ_preference_slots_preference_id_available_on");
    }
}

/// <summary>Database rules for preference_wishes.</summary>
public class PreferenceWishConfiguration : IEntityTypeConfiguration<PreferenceWish>
{
    public void Configure(EntityTypeBuilder<PreferenceWish> builder)
    {
        builder.ToTable("preference_wishes");
        // One row per attribute: a member cannot want and avoid the same thing.
        builder.HasKey(x => new { x.PreferenceId, x.TagId });

        builder.Property(x => x.PreferenceId).HasColumnType("int");
        builder.Property(x => x.TagId).HasColumnType("int");
        builder.Property(x => x.Wanted).HasColumnType("bit");
        builder.Property(x => x.FromText).HasColumnType("bit").HasDefaultValue(false);

        builder.HasOne(x => x.Preference).WithMany(x => x.PreferenceWishes).HasForeignKey(x => x.PreferenceId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_preference_wishes_preference_id");
        builder.HasOne(x => x.Tag).WithMany().HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_preference_wishes_tag_id");
        builder.HasIndex(x => x.TagId).HasDatabaseName("IX_preference_wishes_tag_id");
    }
}

/// <summary>Database rules for preference_choices.</summary>
public class PreferenceChoiceConfiguration : IEntityTypeConfiguration<PreferenceChoice>
{
    public void Configure(EntityTypeBuilder<PreferenceChoice> builder)
    {
        builder.ToTable("preference_choices");
        builder.HasKey(x => new { x.PreferenceId, x.OptionId });

        builder.Property(x => x.PreferenceId).HasColumnType("int");
        builder.Property(x => x.OptionId).HasColumnType("int");

        builder.HasOne(x => x.Preference).WithMany(x => x.PreferenceChoices).HasForeignKey(x => x.PreferenceId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_preference_choices_preference_id");
        builder.HasOne(x => x.Option).WithMany().HasForeignKey(x => x.OptionId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_preference_choices_option_id");
    }
}
