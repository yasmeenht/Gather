using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEventStudio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_rooms_event_values",
                table: "rooms");

            migrationBuilder.DropCheckConstraint(
                name: "CK_request_events_kind",
                table: "request_events");

            migrationBuilder.DropCheckConstraint(
                name: "CK_offer_items_unit",
                table: "offer_items");

            migrationBuilder.DropCheckConstraint(
                name: "CK_event_features_unit",
                table: "event_features");

            migrationBuilder.AlterColumn<string>(
                name: "note",
                table: "rooms",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(240)",
                oldMaxLength: 240,
                oldNullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "event_time",
                table: "rooms",
                type: "time(0)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "always_included",
                table: "event_features",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "available",
                table: "event_features",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "event_features",
                type: "varchar(20)",
                nullable: false,
                defaultValue: "other");

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "event_features",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "image_url",
                table: "event_features",
                type: "varchar(300)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "event_proposals",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    request_id = table.Column<int>(type: "int", nullable: false),
                    version = table.Column<int>(type: "int", nullable: false),
                    side = table.Column<string>(type: "varchar(20)", nullable: false),
                    author_id = table.Column<int>(type: "int", nullable: false),
                    total = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    cancellation_policy = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    organiser_approved_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    customer_approved_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    valid_until = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    extra_accepted = table.Column<decimal>(type: "decimal(10,2)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_proposals", x => x.id);
                    table.CheckConstraint("CK_event_proposals_side", "side IN ('customer', 'organiser')");
                    table.CheckConstraint("CK_event_proposals_values", "version >= 1 AND total > 0 AND (extra_accepted IS NULL OR extra_accepted > 0)");
                    table.ForeignKey(
                        name: "FK_event_proposals_author_id",
                        column: x => x.author_id,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_event_proposals_request_id",
                        column: x => x.request_id,
                        principalTable: "partner_requests",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "event_settings",
                columns: table => new
                {
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    events_per_day = table.Column<byte>(type: "tinyint", nullable: false),
                    minimum_order = table.Column<decimal>(type: "decimal(10,2)", nullable: true),
                    offer_days = table.Column<byte>(type: "tinyint", nullable: false),
                    cancellation_policy = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_settings", x => x.partner_id);
                    table.CheckConstraint("CK_event_settings_events_per_day", "events_per_day BETWEEN 1 AND 20");
                    table.CheckConstraint("CK_event_settings_minimum_order", "minimum_order IS NULL OR minimum_order > 0");
                    table.CheckConstraint("CK_event_settings_offer_days", "offer_days BETWEEN 1 AND 60");
                    table.ForeignKey(
                        name: "FK_event_settings_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "event_studios",
                columns: table => new
                {
                    request_id = table.Column<int>(type: "int", nullable: false),
                    turn = table.Column<string>(type: "varchar(20)", nullable: false),
                    turn_since = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    draft = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    draft_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    opened_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    stamp = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_studios", x => x.request_id);
                    table.CheckConstraint("CK_event_studios_turn", "turn IN ('customer', 'organiser')");
                    table.ForeignKey(
                        name: "FK_event_studios_request_id",
                        column: x => x.request_id,
                        principalTable: "partner_requests",
                        principalColumn: "id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_rooms_event_time",
                table: "rooms",
                sql: "event_time IS NULL OR gather_type = 'other'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_rooms_event_values",
                table: "rooms",
                sql: "event_budget > 0 AND guest_count BETWEEN 1 AND 1000");

            migrationBuilder.AddCheckConstraint(
                name: "CK_request_events_kind",
                table: "request_events",
                sql: "[kind] IN ('created', 'status', 'offer', 'imported', 'opened', 'approved', 'taken_back')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_offer_items_unit",
                table: "offer_items",
                sql: "[unit] IN ('per_item', 'per_guest', 'per_event', 'per_hour')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_event_features_available",
                table: "event_features",
                sql: "available IS NULL OR available >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_event_features_category",
                table: "event_features",
                sql: "category IN ('furniture', 'decoration', 'flowers', 'balloons', 'lighting', 'sound', 'photography', 'catering', 'entertainment', 'staff', 'delivery', 'other')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_event_features_unit",
                table: "event_features",
                sql: "unit IN ('per_item', 'per_guest', 'per_event', 'per_hour')");

            migrationBuilder.CreateIndex(
                name: "IX_event_proposals_author_id",
                table: "event_proposals",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "UQ_event_proposals_request_id_version",
                table: "event_proposals",
                columns: new[] { "request_id", "version" },
                unique: true);

            // Offers from before the studio become its first versions. The organiser agreed by sending them; prices without an end date stay valid.
            migrationBuilder.Sql("""
                INSERT INTO event_studios (request_id, turn, turn_since, opened_at, stamp)
                SELECT r.id, 'customer', COALESCE(r.offered_at, r.updated_at, r.created_at), COALESCE(r.offered_at, r.created_at), 1
                FROM partner_requests r INNER JOIN rooms ON rooms.id = r.room_id INNER JOIN partners p ON p.id = r.partner_id
                WHERE r.offer_version IS NOT NULL AND rooms.gather_type = 'other' AND p.partner_type = 'events';

                INSERT INTO event_proposals (request_id, version, side, author_id, total, created_at, organiser_approved_at, customer_approved_at)
                SELECT r.id, lines.version, 'organiser', p.owner_id, lines.total, COALESCE(r.offered_at, r.created_at),
                    CASE WHEN lines.version = r.offer_version THEN COALESCE(r.offered_at, r.created_at) END,
                    CASE WHEN lines.version = r.offer_version AND r.intent = 'reservation' THEN COALESCE(r.updated_at, r.offered_at, r.created_at) END
                FROM event_studios s INNER JOIN partner_requests r ON r.id = s.request_id INNER JOIN partners p ON p.id = r.partner_id
                CROSS APPLY (SELECT o.version, SUM(o.line_total) AS total FROM offer_items o WHERE o.request_id = r.id GROUP BY o.version HAVING SUM(o.line_total) > 0) lines;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "event_proposals");

            migrationBuilder.DropTable(
                name: "event_settings");

            migrationBuilder.DropTable(
                name: "event_studios");

            migrationBuilder.DropCheckConstraint(
                name: "CK_rooms_event_time",
                table: "rooms");

            migrationBuilder.DropCheckConstraint(
                name: "CK_rooms_event_values",
                table: "rooms");

            migrationBuilder.DropCheckConstraint(
                name: "CK_request_events_kind",
                table: "request_events");

            migrationBuilder.DropCheckConstraint(
                name: "CK_offer_items_unit",
                table: "offer_items");

            migrationBuilder.DropCheckConstraint(
                name: "CK_event_features_available",
                table: "event_features");

            migrationBuilder.DropCheckConstraint(
                name: "CK_event_features_category",
                table: "event_features");

            migrationBuilder.DropCheckConstraint(
                name: "CK_event_features_unit",
                table: "event_features");

            migrationBuilder.DropColumn(
                name: "event_time",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "always_included",
                table: "event_features");

            migrationBuilder.DropColumn(
                name: "available",
                table: "event_features");

            migrationBuilder.DropColumn(
                name: "category",
                table: "event_features");

            migrationBuilder.DropColumn(
                name: "description",
                table: "event_features");

            migrationBuilder.DropColumn(
                name: "image_url",
                table: "event_features");

            migrationBuilder.AlterColumn<string>(
                name: "note",
                table: "rooms",
                type: "nvarchar(240)",
                maxLength: 240,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_rooms_event_values",
                table: "rooms",
                sql: "event_budget > 0 AND guest_count BETWEEN 1 AND 100");

            migrationBuilder.AddCheckConstraint(
                name: "CK_request_events_kind",
                table: "request_events",
                sql: "[kind] IN ('created', 'status', 'offer', 'imported')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_offer_items_unit",
                table: "offer_items",
                sql: "[unit] IN ('per_event', 'per_guest')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_event_features_unit",
                table: "event_features",
                sql: "unit IN ('per_event', 'per_guest')");
        }
    }
}
