using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MasterpieceMVC.Data.Configurations;

/// <summary>Database rules for cities.</summary>
public class CityConfiguration : IEntityTypeConfiguration<City>
{
    public void Configure(EntityTypeBuilder<City> builder)
    {
        builder.ToTable("cities", table =>
        {
            table.HasCheckConstraint("CK_cities_region", "[region] IN ('north', 'central', 'south')");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.Name).HasMaxLength(60).HasColumnType("nvarchar(60)");
        builder.Property(x => x.Region).HasMaxLength(20).HasColumnType("varchar(20)");

        builder.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UQ_cities_name");

        builder.HasData(
            new City { Id = 1, Name = "Amman", Region = "central" },
            new City { Id = 2, Name = "Irbid", Region = "north" },
            new City { Id = 3, Name = "Ajloun", Region = "north" },
            new City { Id = 4, Name = "Jerash", Region = "north" },
            new City { Id = 5, Name = "Aqaba", Region = "south" },
            new City { Id = 6, Name = "Madaba", Region = "central" },
            new City { Id = 7, Name = "Salt", Region = "central" },
            new City { Id = 8, Name = "Wadi Musa (Petra)", Region = "south" });
    }
}

/// <summary>Database rules for tags.</summary>
public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("tags", table =>
        {
            table.HasCheckConstraint("CK_tags_kind", "[kind] IN ('cuisine', 'dietary', 'atmosphere', 'setting', 'activity', 'intensity', 'theme', 'language', 'occasion', 'expertise', 'detail', 'style', 'walking', 'access')");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.Kind).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Name).HasMaxLength(60).HasColumnType("nvarchar(60)");
        builder.Property(x => x.IsSystem).HasColumnType("bit").HasDefaultValue(false);

        builder.HasIndex(x => new { x.Kind, x.Name }).IsUnique().HasDatabaseName("UQ_tags_kind_name");

        builder.HasData(
            new Tag { Id = 1, Kind = "cuisine", Name = "Levantine", IsSystem = true },
            new Tag { Id = 2, Kind = "cuisine", Name = "Grill", IsSystem = true },
            new Tag { Id = 3, Kind = "cuisine", Name = "Italian", IsSystem = true },
            new Tag { Id = 4, Kind = "cuisine", Name = "Burgers", IsSystem = true },
            new Tag { Id = 5, Kind = "cuisine", Name = "Seafood", IsSystem = true },
            new Tag { Id = 6, Kind = "cuisine", Name = "Street food", IsSystem = true },
            new Tag { Id = 7, Kind = "cuisine", Name = "Café & dessert", IsSystem = true },
            new Tag { Id = 8, Kind = "dietary", Name = "Vegetarian options", IsSystem = true },
            new Tag { Id = 9, Kind = "dietary", Name = "Vegan", IsSystem = true },
            new Tag { Id = 10, Kind = "dietary", Name = "Gluten-free", IsSystem = true },
            new Tag { Id = 11, Kind = "dietary", Name = "Allergy requests", IsSystem = true },
            new Tag { Id = 12, Kind = "atmosphere", Name = "Quiet", IsSystem = true },
            new Tag { Id = 13, Kind = "atmosphere", Name = "Lively", IsSystem = true },
            new Tag { Id = 14, Kind = "atmosphere", Name = "Rooftop", IsSystem = true },
            new Tag { Id = 15, Kind = "atmosphere", Name = "Garden", IsSystem = true },
            new Tag { Id = 16, Kind = "setting", Name = "Indoor", IsSystem = true },
            new Tag { Id = 17, Kind = "setting", Name = "Outdoor", IsSystem = true },
            new Tag { Id = 18, Kind = "activity", Name = "Padel", IsSystem = true },
            new Tag { Id = 19, Kind = "activity", Name = "Football", IsSystem = true },
            new Tag { Id = 20, Kind = "activity", Name = "Basketball", IsSystem = true },
            new Tag { Id = 21, Kind = "activity", Name = "Tennis", IsSystem = true },
            new Tag { Id = 22, Kind = "activity", Name = "Bowling", IsSystem = true },
            new Tag { Id = 23, Kind = "activity", Name = "Escape rooms", IsSystem = true },
            new Tag { Id = 24, Kind = "activity", Name = "Board games", IsSystem = true },
            new Tag { Id = 25, Kind = "activity", Name = "Workshops", IsSystem = true },
            new Tag { Id = 26, Kind = "activity", Name = "Hiking", IsSystem = true },
            new Tag { Id = 27, Kind = "activity", Name = "Cycling", IsSystem = true },
            new Tag { Id = 28, Kind = "activity", Name = "Climbing", IsSystem = true },
            new Tag { Id = 29, Kind = "activity", Name = "Water activities", IsSystem = true },
            new Tag { Id = 30, Kind = "activity", Name = "Music & entertainment", IsSystem = true },
            new Tag { Id = 31, Kind = "intensity", Name = "Chill", IsSystem = true },
            new Tag { Id = 32, Kind = "intensity", Name = "Moderate", IsSystem = true },
            new Tag { Id = 33, Kind = "intensity", Name = "Intense", IsSystem = true },
            new Tag { Id = 34, Kind = "theme", Name = "History", IsSystem = true },
            new Tag { Id = 35, Kind = "theme", Name = "Culture", IsSystem = true },
            new Tag { Id = 36, Kind = "theme", Name = "Nature", IsSystem = true },
            new Tag { Id = 37, Kind = "theme", Name = "Food", IsSystem = true },
            new Tag { Id = 38, Kind = "theme", Name = "Adventure", IsSystem = true },
            new Tag { Id = 39, Kind = "theme", Name = "Relaxation", IsSystem = true },
            new Tag { Id = 40, Kind = "theme", Name = "Landmarks", IsSystem = true },
            new Tag { Id = 41, Kind = "theme", Name = "Hidden gems", IsSystem = true },
            new Tag { Id = 42, Kind = "language", Name = "Arabic", IsSystem = true },
            new Tag { Id = 43, Kind = "language", Name = "English", IsSystem = true },
            new Tag { Id = 44, Kind = "language", Name = "French", IsSystem = true },
            new Tag { Id = 45, Kind = "language", Name = "German", IsSystem = true },
            new Tag { Id = 46, Kind = "language", Name = "Spanish", IsSystem = true },
            new Tag { Id = 47, Kind = "language", Name = "Russian", IsSystem = true },
            new Tag { Id = 48, Kind = "occasion", Name = "Birthday", IsSystem = true },
            new Tag { Id = 49, Kind = "occasion", Name = "Graduation", IsSystem = true },
            new Tag { Id = 50, Kind = "occasion", Name = "Wedding", IsSystem = true },
            new Tag { Id = 51, Kind = "occasion", Name = "Engagement", IsSystem = true },
            new Tag { Id = 52, Kind = "occasion", Name = "Family gathering", IsSystem = true },
            new Tag { Id = 53, Kind = "occasion", Name = "Study session", IsSystem = true },
            new Tag { Id = 54, Kind = "occasion", Name = "Other celebration", IsSystem = true },
            // High ids: a database in use already gave the next numbers to tags that providers typed.
            new Tag { Id = 1001, Kind = "style", Name = "Competitive", IsSystem = true },
            new Tag { Id = 1002, Kind = "style", Name = "Teamwork", IsSystem = true },
            new Tag { Id = 1003, Kind = "style", Name = "Creative", IsSystem = true },
            new Tag { Id = 1004, Kind = "style", Name = "Learning", IsSystem = true },
            new Tag { Id = 1005, Kind = "style", Name = "Beginner friendly", IsSystem = true },
            new Tag { Id = 1006, Kind = "style", Name = "Family friendly", IsSystem = true },
            new Tag { Id = 1007, Kind = "style", Name = "Casual", IsSystem = true },
            new Tag { Id = 1008, Kind = "style", Name = "Elegant", IsSystem = true },
            new Tag { Id = 1009, Kind = "style", Name = "Live music", IsSystem = true },
            new Tag { Id = 1010, Kind = "style", Name = "Scenic view", IsSystem = true },
            new Tag { Id = 1011, Kind = "walking", Name = "Easy walk", IsSystem = true },
            new Tag { Id = 1012, Kind = "walking", Name = "Moderate walk", IsSystem = true },
            new Tag { Id = 1013, Kind = "walking", Name = "Hard walk", IsSystem = true },
            new Tag { Id = 1014, Kind = "access", Name = "Step-free access", IsSystem = true },
            new Tag { Id = 1015, Kind = "access", Name = "Has stairs", IsSystem = true });
    }
}

/// <summary>Database rules for preference_options.</summary>
public class PreferenceOptionConfiguration : IEntityTypeConfiguration<PreferenceOption>
{
    public void Configure(EntityTypeBuilder<PreferenceOption> builder)
    {
        builder.ToTable("preference_options", table =>
        {
            table.HasCheckConstraint("CK_preference_options_gather_type", "[gather_type] IN ('restaurant', 'activity', 'tourism', 'other')");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnType("int");
        builder.Property(x => x.GatherType).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.Question).HasMaxLength(20).HasColumnType("varchar(20)");
        builder.Property(x => x.AllowsMany).HasColumnType("bit").HasDefaultValue(false);
        builder.Property(x => x.Label).HasMaxLength(60).HasColumnType("nvarchar(60)");
        builder.Property(x => x.SortOrder).HasColumnType("smallint").HasDefaultValue((short)0);

        builder.HasIndex(x => new { x.GatherType, x.Question, x.Label }).IsUnique().HasDatabaseName("UQ_preference_options_gather_type_question_label");

        builder.HasData(
            new PreferenceOption { Id = 1, GatherType = "restaurant", Question = "cuisine", AllowsMany = true, Label = "Levantine", SortOrder = 1 },
            new PreferenceOption { Id = 2, GatherType = "restaurant", Question = "cuisine", AllowsMany = true, Label = "Grill", SortOrder = 2 },
            new PreferenceOption { Id = 3, GatherType = "restaurant", Question = "cuisine", AllowsMany = true, Label = "Vegetarian", SortOrder = 3 },
            new PreferenceOption { Id = 4, GatherType = "restaurant", Question = "cuisine", AllowsMany = true, Label = "Street food", SortOrder = 4 },
            new PreferenceOption { Id = 5, GatherType = "restaurant", Question = "cuisine", AllowsMany = true, Label = "Café & dessert", SortOrder = 5 },
            new PreferenceOption { Id = 6, GatherType = "restaurant", Question = "cuisine", AllowsMany = true, Label = "Anything", SortOrder = 6 },
            new PreferenceOption { Id = 7, GatherType = "restaurant", Question = "diet", AllowsMany = true, Label = "Vegetarian options", SortOrder = 1 },
            new PreferenceOption { Id = 8, GatherType = "restaurant", Question = "diet", AllowsMany = true, Label = "Vegan", SortOrder = 2 },
            new PreferenceOption { Id = 9, GatherType = "restaurant", Question = "diet", AllowsMany = true, Label = "Gluten-free", SortOrder = 3 },
            new PreferenceOption { Id = 10, GatherType = "restaurant", Question = "diet", AllowsMany = true, Label = "Allergies", SortOrder = 4 },
            new PreferenceOption { Id = 11, GatherType = "restaurant", Question = "mood", AllowsMany = true, Label = "Quiet", SortOrder = 1 },
            new PreferenceOption { Id = 12, GatherType = "restaurant", Question = "mood", AllowsMany = true, Label = "Lively", SortOrder = 2 },
            new PreferenceOption { Id = 13, GatherType = "restaurant", Question = "mood", AllowsMany = true, Label = "Rooftop", SortOrder = 3 },
            new PreferenceOption { Id = 14, GatherType = "restaurant", Question = "mood", AllowsMany = true, Label = "Garden", SortOrder = 4 },
            new PreferenceOption { Id = 15, GatherType = "restaurant", Question = "env", AllowsMany = false, Label = "Indoor", SortOrder = 1 },
            new PreferenceOption { Id = 16, GatherType = "restaurant", Question = "env", AllowsMany = false, Label = "Outdoor", SortOrder = 2 },
            new PreferenceOption { Id = 17, GatherType = "restaurant", Question = "env", AllowsMany = false, Label = "Either", SortOrder = 3 },
            new PreferenceOption { Id = 18, GatherType = "activity", Question = "act", AllowsMany = true, Label = "Sports & courts", SortOrder = 1 },
            new PreferenceOption { Id = 19, GatherType = "activity", Question = "act", AllowsMany = true, Label = "Outdoor & adventure", SortOrder = 2 },
            new PreferenceOption { Id = 20, GatherType = "activity", Question = "act", AllowsMany = true, Label = "Games & challenges", SortOrder = 3 },
            new PreferenceOption { Id = 21, GatherType = "activity", Question = "act", AllowsMany = true, Label = "Creative & workshops", SortOrder = 4 },
            new PreferenceOption { Id = 22, GatherType = "activity", Question = "act", AllowsMany = true, Label = "Water & swimming", SortOrder = 5 },
            new PreferenceOption { Id = 23, GatherType = "activity", Question = "act", AllowsMany = true, Label = "Music & entertainment", SortOrder = 6 },
            new PreferenceOption { Id = 24, GatherType = "activity", Question = "act", AllowsMany = true, Label = "Open to anything", SortOrder = 7 },
            new PreferenceOption { Id = 25, GatherType = "activity", Question = "inout", AllowsMany = false, Label = "Indoor", SortOrder = 1 },
            new PreferenceOption { Id = 26, GatherType = "activity", Question = "inout", AllowsMany = false, Label = "Outdoor", SortOrder = 2 },
            new PreferenceOption { Id = 27, GatherType = "activity", Question = "inout", AllowsMany = false, Label = "Either", SortOrder = 3 },
            new PreferenceOption { Id = 28, GatherType = "activity", Question = "level", AllowsMany = false, Label = "Chill", SortOrder = 1 },
            new PreferenceOption { Id = 29, GatherType = "activity", Question = "level", AllowsMany = false, Label = "Moderate", SortOrder = 2 },
            new PreferenceOption { Id = 30, GatherType = "activity", Question = "level", AllowsMany = false, Label = "Intense", SortOrder = 3 },
            new PreferenceOption { Id = 31, GatherType = "tourism", Question = "kind", AllowsMany = true, Label = "History", SortOrder = 1 },
            new PreferenceOption { Id = 32, GatherType = "tourism", Question = "kind", AllowsMany = true, Label = "Culture", SortOrder = 2 },
            new PreferenceOption { Id = 33, GatherType = "tourism", Question = "kind", AllowsMany = true, Label = "Nature", SortOrder = 3 },
            new PreferenceOption { Id = 34, GatherType = "tourism", Question = "kind", AllowsMany = true, Label = "Food", SortOrder = 4 },
            new PreferenceOption { Id = 35, GatherType = "tourism", Question = "kind", AllowsMany = true, Label = "Adventure", SortOrder = 5 },
            new PreferenceOption { Id = 36, GatherType = "tourism", Question = "kind", AllowsMany = true, Label = "Relaxation", SortOrder = 6 },
            new PreferenceOption { Id = 37, GatherType = "tourism", Question = "kind", AllowsMany = true, Label = "Landmarks", SortOrder = 7 },
            new PreferenceOption { Id = 38, GatherType = "tourism", Question = "kind", AllowsMany = true, Label = "Hidden gems", SortOrder = 8 },
            new PreferenceOption { Id = 39, GatherType = "tourism", Question = "len", AllowsMany = false, Label = "Half day", SortOrder = 1 },
            new PreferenceOption { Id = 40, GatherType = "tourism", Question = "len", AllowsMany = false, Label = "Full day", SortOrder = 2 },
            new PreferenceOption { Id = 41, GatherType = "tourism", Question = "len", AllowsMany = false, Label = "Weekend", SortOrder = 3 },
            new PreferenceOption { Id = 42, GatherType = "tourism", Question = "walk", AllowsMany = false, Label = "Easy", SortOrder = 1 },
            new PreferenceOption { Id = 43, GatherType = "tourism", Question = "walk", AllowsMany = false, Label = "Moderate", SortOrder = 2 },
            new PreferenceOption { Id = 44, GatherType = "tourism", Question = "walk", AllowsMany = false, Label = "Hard", SortOrder = 3 },
            new PreferenceOption { Id = 45, GatherType = "other", Question = "occasion", AllowsMany = false, Label = "Birthday", SortOrder = 1 },
            new PreferenceOption { Id = 46, GatherType = "other", Question = "occasion", AllowsMany = false, Label = "Graduation", SortOrder = 2 },
            new PreferenceOption { Id = 47, GatherType = "other", Question = "occasion", AllowsMany = false, Label = "Study session", SortOrder = 3 },
            new PreferenceOption { Id = 48, GatherType = "other", Question = "occasion", AllowsMany = false, Label = "Family gathering", SortOrder = 4 },
            new PreferenceOption { Id = 49, GatherType = "other", Question = "space", AllowsMany = true, Label = "Private venue", SortOrder = 1 },
            new PreferenceOption { Id = 50, GatherType = "other", Question = "space", AllowsMany = true, Label = "Study house", SortOrder = 2 },
            new PreferenceOption { Id = 51, GatherType = "other", Question = "space", AllowsMany = true, Label = "Garden", SortOrder = 3 },
            new PreferenceOption { Id = 52, GatherType = "other", Question = "space", AllowsMany = true, Label = "Rooftop", SortOrder = 4 },
            new PreferenceOption { Id = 53, GatherType = "other", Question = "space", AllowsMany = true, Label = "Café", SortOrder = 5 },
            new PreferenceOption { Id = 54, GatherType = "other", Question = "support", AllowsMany = false, Label = "Space only", SortOrder = 1 },
            new PreferenceOption { Id = 55, GatherType = "other", Question = "support", AllowsMany = false, Label = "Decorations & setup", SortOrder = 2 },
            new PreferenceOption { Id = 56, GatherType = "other", Question = "support", AllowsMany = false, Label = "Full event planning", SortOrder = 3 },
            new PreferenceOption { Id = 57, GatherType = "other", Question = "vibe", AllowsMany = true, Label = "Calm & focused", SortOrder = 1 },
            new PreferenceOption { Id = 58, GatherType = "other", Question = "vibe", AllowsMany = true, Label = "Cozy & relaxed", SortOrder = 2 },
            new PreferenceOption { Id = 59, GatherType = "other", Question = "vibe", AllowsMany = true, Label = "Lively & festive", SortOrder = 3 },
            new PreferenceOption { Id = 60, GatherType = "other", Question = "inout", AllowsMany = false, Label = "Indoor", SortOrder = 1 },
            new PreferenceOption { Id = 61, GatherType = "other", Question = "inout", AllowsMany = false, Label = "Outdoor", SortOrder = 2 },
            new PreferenceOption { Id = 62, GatherType = "other", Question = "inout", AllowsMany = false, Label = "Either", SortOrder = 3 });
    }
}

/// <summary>Database rules for option_tags.</summary>
public class OptionTagConfiguration : IEntityTypeConfiguration<OptionTag>
{
    public void Configure(EntityTypeBuilder<OptionTag> builder)
    {
        builder.ToTable("option_tags");
        builder.HasKey(x => new { x.OptionId, x.TagId });

        builder.Property(x => x.OptionId).HasColumnType("int");
        builder.Property(x => x.TagId).HasColumnType("int");

        builder.HasOne(x => x.Option).WithMany(x => x.OptionTags).HasForeignKey(x => x.OptionId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_option_tags_option_id");
        builder.HasOne(x => x.Tag).WithMany(x => x.OptionTags).HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_option_tags_tag_id");

        builder.HasData(
            new OptionTag { OptionId = 1, TagId = 1 },
            new OptionTag { OptionId = 2, TagId = 2 },
            new OptionTag { OptionId = 3, TagId = 8 },
            new OptionTag { OptionId = 4, TagId = 6 },
            new OptionTag { OptionId = 5, TagId = 7 },
            new OptionTag { OptionId = 7, TagId = 8 },
            new OptionTag { OptionId = 8, TagId = 9 },
            new OptionTag { OptionId = 9, TagId = 10 },
            new OptionTag { OptionId = 10, TagId = 11 },
            new OptionTag { OptionId = 11, TagId = 12 },
            new OptionTag { OptionId = 12, TagId = 13 },
            new OptionTag { OptionId = 13, TagId = 14 },
            new OptionTag { OptionId = 14, TagId = 15 },
            new OptionTag { OptionId = 15, TagId = 16 },
            new OptionTag { OptionId = 16, TagId = 17 },
            new OptionTag { OptionId = 18, TagId = 18 },
            new OptionTag { OptionId = 18, TagId = 19 },
            new OptionTag { OptionId = 18, TagId = 20 },
            new OptionTag { OptionId = 18, TagId = 21 },
            new OptionTag { OptionId = 19, TagId = 26 },
            new OptionTag { OptionId = 19, TagId = 27 },
            new OptionTag { OptionId = 19, TagId = 28 },
            new OptionTag { OptionId = 20, TagId = 22 },
            new OptionTag { OptionId = 20, TagId = 23 },
            new OptionTag { OptionId = 20, TagId = 24 },
            new OptionTag { OptionId = 21, TagId = 25 },
            new OptionTag { OptionId = 22, TagId = 29 },
            new OptionTag { OptionId = 23, TagId = 30 },
            new OptionTag { OptionId = 25, TagId = 16 },
            new OptionTag { OptionId = 26, TagId = 17 },
            new OptionTag { OptionId = 28, TagId = 31 },
            new OptionTag { OptionId = 29, TagId = 32 },
            new OptionTag { OptionId = 30, TagId = 33 },
            new OptionTag { OptionId = 31, TagId = 34 },
            new OptionTag { OptionId = 32, TagId = 35 },
            new OptionTag { OptionId = 33, TagId = 36 },
            new OptionTag { OptionId = 34, TagId = 37 },
            new OptionTag { OptionId = 35, TagId = 38 },
            new OptionTag { OptionId = 36, TagId = 39 },
            new OptionTag { OptionId = 37, TagId = 40 },
            new OptionTag { OptionId = 38, TagId = 41 },
            // Walking level of a trip: Easy, Moderate, Hard.
            new OptionTag { OptionId = 42, TagId = 1011 },
            new OptionTag { OptionId = 43, TagId = 1012 },
            new OptionTag { OptionId = 44, TagId = 1013 },
            new OptionTag { OptionId = 45, TagId = 48 },
            new OptionTag { OptionId = 46, TagId = 49 },
            new OptionTag { OptionId = 47, TagId = 53 },
            new OptionTag { OptionId = 48, TagId = 52 },
            new OptionTag { OptionId = 51, TagId = 15 },
            new OptionTag { OptionId = 52, TagId = 14 },
            new OptionTag { OptionId = 57, TagId = 12 },
            new OptionTag { OptionId = 59, TagId = 13 },
            new OptionTag { OptionId = 60, TagId = 16 },
            new OptionTag { OptionId = 61, TagId = 17 });
    }
}
