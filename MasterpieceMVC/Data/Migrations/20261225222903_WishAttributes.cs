using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class WishAttributes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_tags_kind",
                table: "tags");

            migrationBuilder.AddColumn<bool>(
                name: "needs_step_free",
                table: "preferences",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "wish_checked",
                table: "preferences",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "preference_wishes",
                columns: table => new
                {
                    preference_id = table.Column<int>(type: "int", nullable: false),
                    tag_id = table.Column<int>(type: "int", nullable: false),
                    wanted = table.Column<bool>(type: "bit", nullable: false),
                    from_text = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_preference_wishes", x => new { x.preference_id, x.tag_id });
                    table.ForeignKey(
                        name: "FK_preference_wishes_preference_id",
                        column: x => x.preference_id,
                        principalTable: "preferences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_preference_wishes_tag_id",
                        column: x => x.tag_id,
                        principalTable: "tags",
                        principalColumn: "id");
                });

            migrationBuilder.InsertData(
                table: "tags",
                columns: new[] { "id", "is_system", "kind", "name" },
                values: new object[,]
                {
                    { 1001, true, "style", "Competitive" },
                    { 1002, true, "style", "Teamwork" },
                    { 1003, true, "style", "Creative" },
                    { 1004, true, "style", "Learning" },
                    { 1005, true, "style", "Beginner friendly" },
                    { 1006, true, "style", "Family friendly" },
                    { 1007, true, "style", "Casual" },
                    { 1008, true, "style", "Elegant" },
                    { 1009, true, "style", "Live music" },
                    { 1010, true, "style", "Scenic view" },
                    { 1011, true, "walking", "Easy walk" },
                    { 1012, true, "walking", "Moderate walk" },
                    { 1013, true, "walking", "Hard walk" },
                    { 1014, true, "access", "Step-free access" },
                    { 1015, true, "access", "Has stairs" }
                });

            migrationBuilder.InsertData(
                table: "option_tags",
                columns: new[] { "option_id", "tag_id" },
                values: new object[,]
                {
                    { 42, 1011 },
                    { 43, 1012 },
                    { 44, 1013 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_tags_kind",
                table: "tags",
                sql: "[kind] IN ('cuisine', 'dietary', 'atmosphere', 'setting', 'activity', 'intensity', 'theme', 'language', 'occasion', 'expertise', 'detail', 'style', 'walking', 'access')");

            migrationBuilder.CreateIndex(
                name: "IX_preference_wishes_tag_id",
                table: "preference_wishes",
                column: "tag_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "preference_wishes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_tags_kind",
                table: "tags");

            migrationBuilder.DeleteData(
                table: "option_tags",
                keyColumns: new[] { "option_id", "tag_id" },
                keyValues: new object[] { 42, 1011 });

            migrationBuilder.DeleteData(
                table: "option_tags",
                keyColumns: new[] { "option_id", "tag_id" },
                keyValues: new object[] { 43, 1012 });

            migrationBuilder.DeleteData(
                table: "option_tags",
                keyColumns: new[] { "option_id", "tag_id" },
                keyValues: new object[] { 44, 1013 });

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1001);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1002);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1003);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1004);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1005);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1006);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1007);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1008);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1009);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1010);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1014);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1015);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1011);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1012);

            migrationBuilder.DeleteData(
                table: "tags",
                keyColumn: "id",
                keyValue: 1013);

            migrationBuilder.DropColumn(
                name: "needs_step_free",
                table: "preferences");

            migrationBuilder.DropColumn(
                name: "wish_checked",
                table: "preferences");

            migrationBuilder.AddCheckConstraint(
                name: "CK_tags_kind",
                table: "tags",
                sql: "[kind] IN ('cuisine', 'dietary', 'atmosphere', 'setting', 'activity', 'intensity', 'theme', 'language', 'occasion', 'expertise', 'detail')");
        }
    }
}
