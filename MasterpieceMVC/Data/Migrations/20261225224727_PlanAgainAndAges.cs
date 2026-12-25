using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlanAgainAndAges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "replaces_room_id",
                table: "rooms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "youngest_age",
                table: "rooms",
                type: "tinyint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_rooms_replaces_room_id",
                table: "rooms",
                column: "replaces_room_id",
                unique: true,
                filter: "[replaces_room_id] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_rooms_replaces",
                table: "rooms",
                sql: "replaces_room_id <> id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_rooms_youngest_age",
                table: "rooms",
                sql: "youngest_age IS NULL OR (gather_type = 'activity' AND youngest_age <= 99)");

            migrationBuilder.AddForeignKey(
                name: "FK_rooms_replaces_room_id",
                table: "rooms",
                column: "replaces_room_id",
                principalTable: "rooms",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_rooms_replaces_room_id",
                table: "rooms");

            migrationBuilder.DropIndex(
                name: "UX_rooms_replaces_room_id",
                table: "rooms");

            migrationBuilder.DropCheckConstraint(
                name: "CK_rooms_replaces",
                table: "rooms");

            migrationBuilder.DropCheckConstraint(
                name: "CK_rooms_youngest_age",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "replaces_room_id",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "youngest_age",
                table: "rooms");
        }
    }
}
