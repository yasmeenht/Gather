using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

/// <summary>Database rules for albums.</summary>
public class AlbumConfiguration : IEntityTypeConfiguration<Album>
{
    public void Configure(EntityTypeBuilder<Album> builder)
    {
        builder.ToTable("albums", table =>
        {
            table.HasCheckConstraint("CK_albums_theme", "[theme] IN ('scrapbook', 'sunny', 'lilac', 'midnight', 'garden', 'cobalt')");
            table.HasCheckConstraint("CK_albums_layout", "[layout] IN ('scrap', 'collage', 'polaroid', 'wall')");
            table.HasCheckConstraint("CK_albums_texture", "[texture] IN ('paper', 'dots', 'grid', 'lines', 'stars', 'none')");
            table.HasCheckConstraint("CK_albums_frame", "[frame] IN ('pola', 'print', 'bare')");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.RoomId).HasColumnType("int");
        builder.Property(x => x.Title).HasMaxLength(100).HasColumnType("nvarchar(100)");
        builder.Property(x => x.StickyNote).HasMaxLength(70).HasColumnType("nvarchar(70)");
        builder.Property(x => x.Theme).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("scrapbook");
        builder.Property(x => x.Layout).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("scrap");
        builder.Property(x => x.Background).HasMaxLength(7).HasColumnType("char(7)").HasDefaultValue("#F5EEDF");
        builder.Property(x => x.Accent).HasMaxLength(7).HasColumnType("char(7)").HasDefaultValue("#FF6A4D");
        builder.Property(x => x.Texture).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("paper");
        builder.Property(x => x.Frame).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("pola");
        builder.Property(x => x.ShowTape).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.ShowPins).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.ShowDoodles).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.ShowExtras).HasColumnType("bit").HasDefaultValue(true);
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Room).WithOne(x => x.Album).HasForeignKey<Album>(x => x.RoomId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_albums_room_id");
    }
}

/// <summary>Database rules for photos.</summary>
public class PhotoConfiguration : IEntityTypeConfiguration<Photo>
{
    public void Configure(EntityTypeBuilder<Photo> builder)
    {
        builder.ToTable("photos", table =>
        {
            table.HasCheckConstraint("CK_photos_size", "[size] IN ('s', 'm', 'l')");
            table.HasCheckConstraint("CK_photos_look", "[look] IN ('none', 'warm', 'fade', 'bw', 'pop')");
            table.HasCheckConstraint("CK_photos_tilt", "rotation BETWEEN -14 AND 14");
            table.HasCheckConstraint("CK_photos_shared", "source_photo_id IS NULL OR album_id IS NOT NULL");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.UserId).HasColumnType("int");
        builder.Property(x => x.AlbumId).HasColumnType("int");
        builder.Property(x => x.SourcePhotoId).HasColumnType("int");
        builder.Property(x => x.Url).HasMaxLength(500).HasColumnType("nvarchar(500)");
        builder.Property(x => x.Caption).HasMaxLength(60).HasColumnType("nvarchar(60)");
        builder.Property(x => x.Location).HasMaxLength(140).HasColumnType("nvarchar(140)");
        builder.Property(x => x.AspectRatio).HasColumnType("decimal(5,3)");
        builder.Property(x => x.Rotation).HasColumnType("smallint").HasDefaultValue((short)0);
        builder.Property(x => x.Size).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("m");
        builder.Property(x => x.Look).HasMaxLength(20).HasColumnType("varchar(20)").HasDefaultValue("none");
        builder.Property(x => x.SortOrder).HasColumnType("smallint").HasDefaultValue((short)0);
        builder.Property(x => x.RemovedAt).HasColumnType("datetime2(0)");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_photos_user_id");
        builder.HasOne(x => x.Album).WithMany(x => x.Photos).HasForeignKey(x => x.AlbumId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_photos_album_id");
        builder.HasOne(x => x.SourcePhoto).WithMany().HasForeignKey(x => x.SourcePhotoId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_photos_source_photo_id");

        builder.HasIndex(x => new { x.AlbumId, x.SourcePhotoId }, "UX_photos_shared_once").IsUnique().HasFilter("source_photo_id IS NOT NULL");
        builder.HasIndex(x => new { x.UserId, x.CreatedAt }).HasDatabaseName("IX_photos_user_id_created_at");
        // The filtered index above does not cover every row, so this lookup needs its own.
        builder.HasIndex(x => x.AlbumId).HasDatabaseName("IX_photos_album_id");
    }
}

/// <summary>Database rules for photo_tags.</summary>
public class PhotoTagConfiguration : IEntityTypeConfiguration<PhotoTag>
{
    public void Configure(EntityTypeBuilder<PhotoTag> builder)
    {
        builder.ToTable("photo_tags");
        builder.HasKey(x => new { x.PhotoId, x.UserId });

        builder.Property(x => x.PhotoId).HasColumnType("int");
        builder.Property(x => x.UserId).HasColumnType("int");

        builder.HasOne(x => x.Photo).WithMany(x => x.PhotoTags).HasForeignKey(x => x.PhotoId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_photo_tags_photo_id");
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_photo_tags_user_id");
    }
}

/// <summary>Database rules for photo_likes.</summary>
public class PhotoLikeConfiguration : IEntityTypeConfiguration<PhotoLike>
{
    public void Configure(EntityTypeBuilder<PhotoLike> builder)
    {
        builder.ToTable("photo_likes");
        builder.HasKey(x => new { x.PhotoId, x.UserId });

        builder.Property(x => x.PhotoId).HasColumnType("int");
        builder.Property(x => x.UserId).HasColumnType("int");
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2(0)").HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.Photo).WithMany(x => x.PhotoLikes).HasForeignKey(x => x.PhotoId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_photo_likes_photo_id");
        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_photo_likes_user_id");
    }
}
