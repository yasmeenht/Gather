using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

/// <summary>Database rules for recommendations.</summary>
public class RecommendationConfiguration : IEntityTypeConfiguration<Recommendation>
{
    public void Configure(EntityTypeBuilder<Recommendation> builder)
    {
        builder.ToTable("recommendations", table =>
        {
            table.HasCheckConstraint("CK_recommendations_final", "(is_final = 0 AND planned_date IS NULL AND planned_time IS NULL AND locked_by IS NULL AND locked_at IS NULL) OR (is_final = 1 AND planned_date IS NOT NULL AND planned_time IS NOT NULL AND locked_by IS NOT NULL AND locked_at IS NOT NULL)");
            table.HasCheckConstraint("CK_recommendations_json", "(reasons IS NULL OR ISJSON(reasons) = 1) AND (scores IS NULL OR ISJSON(scores) = 1) AND (rule_scores IS NULL OR ISJSON(rule_scores) = 1)");
            table.HasCheckConstraint("CK_recommendations_ranked_by", "ranked_by IN ('rules', 'groq', 'fake')");
            table.HasCheckConstraint("CK_recommendations_rank", "[rank] BETWEEN 1 AND 3");
            table.HasCheckConstraint("CK_recommendations_score", "match_score BETWEEN 0 AND 100");
            table.HasCheckConstraint("CK_recommendations_one_target", "(partner_id IS NULL AND place_id IS NOT NULL) OR (partner_id IS NOT NULL AND place_id IS NULL)");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.RoomId).HasColumnType("int");
        builder.Property(x => x.Rank).HasColumnType("tinyint");
        builder.Property(x => x.PartnerId).HasColumnType("int");
        builder.Property(x => x.PlaceId).HasColumnType("int");
        builder.Property(x => x.SessionId).HasColumnType("int");
        builder.Property(x => x.RequestId).HasColumnType("int");
        builder.Property(x => x.Title).HasMaxLength(120).HasColumnType("nvarchar(120)");
        builder.Property(x => x.Area).HasMaxLength(140).HasColumnType("nvarchar(140)");
        builder.Property(x => x.MatchScore).HasColumnType("tinyint");
        builder.Property(x => x.EstimatedSpend).HasColumnType("decimal(10,2)");
        builder.Property(x => x.Reasons).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.Scores).HasMaxLength(1000).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.RuleScores).HasMaxLength(1000).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.RankedBy).HasMaxLength(10).HasColumnType("varchar(10)").HasDefaultValue("rules");
        builder.Property(x => x.RankNote).HasMaxLength(300).HasColumnType("nvarchar(300)");
        builder.Property(x => x.IsFinal).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.PlannedDate).HasColumnType("date");
        builder.Property(x => x.PlannedTime).HasColumnType("time(0)");
        builder.Property(x => x.LockedBy).HasColumnType("int");
        builder.Property(x => x.LockedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Room).WithMany(x => x.Recommendations).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_recommendations_room_id");
        builder.HasOne(x => x.Partner).WithMany(x => x.Recommendations).HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_recommendations_partner_id");
        builder.HasOne(x => x.Place).WithMany(x => x.Recommendations).HasForeignKey(x => x.PlaceId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_recommendations_place_id");
        builder.HasOne(x => x.Session).WithMany(x => x.Recommendations).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_recommendations_session_id");
        builder.HasOne(x => x.Tour).WithMany().HasForeignKey(x => x.TourId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_recommendations_tour_id");
        builder.HasOne(x => x.Departure).WithMany().HasForeignKey(x => x.DepartureId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_recommendations_departure_id");
        builder.HasOne(x => x.Request).WithMany(x => x.Recommendations).HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_recommendations_request_id");
        builder.HasOne(x => x.LockedByUser).WithMany().HasForeignKey(x => x.LockedBy).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_recommendations_locked_by");
        builder.HasOne<PartnerRequest>().WithMany().HasForeignKey(x => new { x.RequestId, x.RoomId }).HasPrincipalKey(x => new { x.Id, x.RoomId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_recommendations_request_id_room_id");

        builder.HasIndex(x => new { x.RoomId, x.Rank }).IsUnique().HasDatabaseName("UQ_recommendations_room_id_rank");
        builder.HasAlternateKey(x => new { x.Id, x.RoomId }).HasName("UQ_recommendations_id_room_id");
        builder.HasIndex(x => x.RoomId, "UX_recommendations_one_final").IsUnique().HasFilter("is_final = 1");
    }
}

/// <summary>Database rules for vote_rounds.</summary>
public class VoteRoundConfiguration : IEntityTypeConfiguration<VoteRound>
{
    public void Configure(EntityTypeBuilder<VoteRound> builder)
    {
        builder.ToTable("vote_rounds", table =>
        {
            table.HasCheckConstraint("CK_vote_rounds_status", "[status] IN ('open', 'tied', 'decided', 'reset')");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.RoomId).HasColumnType("int");
        builder.Property(x => x.RoundNo).HasColumnType("tinyint");
        builder.Property(x => x.Status).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("open");
        builder.Property(x => x.OpenedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.ClosedAt).HasColumnType("datetime2(0)");

        builder.HasOne(x => x.Room).WithMany(x => x.VoteRounds).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_vote_rounds_room_id");

        builder.HasIndex(x => new { x.RoomId, x.RoundNo }).IsUnique().HasDatabaseName("UQ_vote_rounds_room_id_round_no");
        builder.HasAlternateKey(x => new { x.Id, x.RoomId }).HasName("UQ_vote_rounds_id_room_id");
        builder.HasIndex(x => x.RoomId, "UX_vote_rounds_one_open").IsUnique().HasFilter("status = 'open'");
    }
}

/// <summary>Database rules for vote_round_options.</summary>
public class VoteRoundOptionConfiguration : IEntityTypeConfiguration<VoteRoundOption>
{
    public void Configure(EntityTypeBuilder<VoteRoundOption> builder)
    {
        builder.ToTable("vote_round_options");
        builder.HasKey(x => new { x.VoteRoundId, x.RecommendationId });

        builder.Property(x => x.VoteRoundId).HasColumnType("int");
        builder.Property(x => x.RecommendationId).HasColumnType("int");
        builder.Property(x => x.RoomId).HasColumnType("int");

        builder.HasOne(x => x.VoteRound).WithMany(x => x.VoteRoundOptions).HasForeignKey(x => x.VoteRoundId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_vote_round_options_vote_round_id");
        builder.HasOne(x => x.Recommendation).WithMany(x => x.VoteRoundOptions).HasForeignKey(x => x.RecommendationId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_vote_round_options_recommendation_id");
        builder.HasOne(x => x.Room).WithMany(x => x.VoteRoundOptions).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_vote_round_options_room_id");
        builder.HasOne<VoteRound>().WithMany().HasForeignKey(x => new { x.VoteRoundId, x.RoomId }).HasPrincipalKey(x => new { x.Id, x.RoomId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_vote_round_options_vote_round_id_room_id");
        builder.HasOne<Recommendation>().WithMany().HasForeignKey(x => new { x.RecommendationId, x.RoomId }).HasPrincipalKey(x => new { x.Id, x.RoomId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_vote_round_options_recommendation_id_room_id");
    }
}

/// <summary>Database rules for votes.</summary>
public class VoteConfiguration : IEntityTypeConfiguration<Vote>
{
    public void Configure(EntityTypeBuilder<Vote> builder)
    {
        builder.ToTable("votes");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.VoteRoundId).HasColumnType("int");
        builder.Property(x => x.MemberId).HasColumnType("int");
        builder.Property(x => x.RecommendationId).HasColumnType("int");
        builder.Property(x => x.RoomId).HasColumnType("int");
        builder.Property(x => x.CastAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.VoteRound).WithMany(x => x.Votes).HasForeignKey(x => x.VoteRoundId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_votes_vote_round_id");
        builder.HasOne(x => x.Member).WithMany(x => x.Votes).HasForeignKey(x => x.MemberId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_votes_member_id");
        builder.HasOne(x => x.Recommendation).WithMany(x => x.Votes).HasForeignKey(x => x.RecommendationId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_votes_recommendation_id");
        builder.HasOne(x => x.Room).WithMany(x => x.Votes).HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_votes_room_id");
        builder.HasOne<VoteRoundOption>().WithMany().HasForeignKey(x => new { x.VoteRoundId, x.RecommendationId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_votes_vote_round_id_recommendation_id");
        builder.HasOne<VoteRound>().WithMany().HasForeignKey(x => new { x.VoteRoundId, x.RoomId }).HasPrincipalKey(x => new { x.Id, x.RoomId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_votes_vote_round_id_room_id");
        builder.HasOne<RoomMember>().WithMany().HasForeignKey(x => new { x.MemberId, x.RoomId }).HasPrincipalKey(x => new { x.Id, x.RoomId }).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_votes_member_id_room_id");

        builder.HasIndex(x => new { x.VoteRoundId, x.MemberId }).IsUnique().HasDatabaseName("UQ_votes_vote_round_id_member_id");
    }
}
