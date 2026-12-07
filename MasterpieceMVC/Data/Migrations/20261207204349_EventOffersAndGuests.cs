using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class EventOffersAndGuests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_room_members_role",
                table: "room_members");

            migrationBuilder.AddColumn<string>(
                name: "rsvp",
                table: "room_members",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "offer_version",
                table: "request_messages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "offer_version",
                table: "partner_requests",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "offer_items",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    request_id = table.Column<int>(type: "int", nullable: false),
                    version = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    source_id = table.Column<int>(type: "int", nullable: false),
                    label = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    unit_price = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    unit = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    quantity = table.Column<short>(type: "smallint", nullable: false),
                    note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    line_total = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_offer_items", x => x.id);
                    table.CheckConstraint("CK_offer_items_kind", "[kind] IN ('package', 'feature')");
                    table.CheckConstraint("CK_offer_items_unit", "[unit] IN ('per_event', 'per_guest')");
                    table.CheckConstraint("CK_offer_items_values", "[version] >= 1 AND [unit_price] > 0 AND [quantity] >= 1");
                    table.ForeignKey(
                        name: "FK_offer_items_request_id",
                        column: x => x.request_id,
                        principalTable: "partner_requests",
                        principalColumn: "id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_room_members_role",
                table: "room_members",
                sql: "[role] IN ('manager', 'member', 'guest')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_room_members_rsvp",
                table: "room_members",
                sql: "[rsvp] IN ('going', 'not_going')");

            migrationBuilder.CreateIndex(
                name: "IX_offer_items_request_id_version",
                table: "offer_items",
                columns: new[] { "request_id", "version" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "offer_items");

            migrationBuilder.DropCheckConstraint(
                name: "CK_room_members_role",
                table: "room_members");

            migrationBuilder.DropCheckConstraint(
                name: "CK_room_members_rsvp",
                table: "room_members");

            migrationBuilder.DropColumn(
                name: "rsvp",
                table: "room_members");

            migrationBuilder.DropColumn(
                name: "offer_version",
                table: "request_messages");

            migrationBuilder.DropColumn(
                name: "offer_version",
                table: "partner_requests");

            migrationBuilder.AddCheckConstraint(
                name: "CK_room_members_role",
                table: "room_members",
                sql: "[role] IN ('manager', 'member')");
        }
    }
}
