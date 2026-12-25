using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTourPackages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_listings_kind",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "wants_guide",
                table: "preferences");

            migrationBuilder.AddColumn<DateTime>(
                name: "self_guided_at",
                table: "rooms",
                type: "datetime2(0)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "self_guided_by",
                table: "rooms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "departure_id",
                table: "recommendations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tour_id",
                table: "recommendations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "closed_weekdays",
                table: "places",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "closes_at",
                table: "places",
                type: "time(0)",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "opens_at",
                table: "places",
                type: "time(0)",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "tour_notice_hours",
                table: "partners",
                type: "smallint",
                nullable: false,
                defaultValue: (short)24);

            migrationBuilder.AddColumn<byte>(
                name: "tours_per_day",
                table: "partners",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)1);

            migrationBuilder.AddColumn<int>(
                name: "departure_id",
                table: "partner_requests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tour_id",
                table: "partner_requests",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "tour_packages",
                columns: table => new
                {
                    listing_id = table.Column<int>(type: "int", nullable: false),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    duration_minutes = table.Column<short>(type: "smallint", nullable: false),
                    fixed_dates = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    group_price = table.Column<decimal>(type: "decimal(10,2)", nullable: false, defaultValue: 0m),
                    person_price = table.Column<decimal>(type: "decimal(10,2)", nullable: false, defaultValue: 0m),
                    entry_included = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    min_group = table.Column<short>(type: "smallint", nullable: false),
                    max_group = table.Column<short>(type: "smallint", nullable: false),
                    meeting_point = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    transport = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "unknown"),
                    included = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    not_included = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    photo_url = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "active")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tour_packages", x => x.listing_id);
                    table.CheckConstraint("CK_tour_packages_price", "group_price >= 0 AND person_price >= 0 AND group_price + person_price > 0");
                    table.CheckConstraint("CK_tour_packages_status", "[status] IN ('active', 'paused')");
                    table.CheckConstraint("CK_tour_packages_transport", "[transport] IN ('included', 'own', 'unknown')");
                    table.CheckConstraint("CK_tour_packages_values", "duration_minutes BETWEEN 30 AND 840 AND min_group >= 1 AND max_group >= min_group");
                    table.ForeignKey(
                        name: "FK_tour_packages_listing_id",
                        column: x => x.listing_id,
                        principalTable: "listings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_tour_packages_listing_id_partner_id",
                        columns: x => new { x.listing_id, x.partner_id },
                        principalTable: "listings",
                        principalColumns: new[] { "id", "partner_id" });
                    table.ForeignKey(
                        name: "FK_tour_packages_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "tour_departures",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    tour_id = table.Column<int>(type: "int", nullable: false),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    seats = table.Column<short>(type: "smallint", nullable: false),
                    other_seats = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "open"),
                    cancelled_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    cancel_reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tour_departures", x => x.id);
                    table.CheckConstraint("CK_tour_departures_seats", "seats >= 1 AND other_seats BETWEEN 0 AND seats");
                    table.CheckConstraint("CK_tour_departures_status", "[status] IN ('open', 'cancelled')");
                    table.ForeignKey(
                        name: "FK_tour_departures_tour_id",
                        column: x => x.tour_id,
                        principalTable: "tour_packages",
                        principalColumn: "listing_id");
                });

            migrationBuilder.CreateTable(
                name: "tour_stops",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    tour_id = table.Column<int>(type: "int", nullable: false),
                    place_id = table.Column<int>(type: "int", nullable: false),
                    position = table.Column<byte>(type: "tinyint", nullable: false),
                    note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tour_stops", x => x.id);
                    table.ForeignKey(
                        name: "FK_tour_stops_place_id",
                        column: x => x.place_id,
                        principalTable: "places",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_tour_stops_tour_id",
                        column: x => x.tour_id,
                        principalTable: "tour_packages",
                        principalColumn: "listing_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_rooms_self_guided_by",
                table: "rooms",
                column: "self_guided_by");

            migrationBuilder.AddCheckConstraint(
                name: "CK_rooms_self_guided",
                table: "rooms",
                sql: "(self_guided_by IS NULL AND self_guided_at IS NULL) OR (self_guided_by IS NOT NULL AND self_guided_at IS NOT NULL AND gather_type = 'tourism' AND wants_guide = 0)");

            migrationBuilder.CreateIndex(
                name: "IX_recommendations_departure_id",
                table: "recommendations",
                column: "departure_id");

            migrationBuilder.CreateIndex(
                name: "IX_recommendations_tour_id",
                table: "recommendations",
                column: "tour_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_places_closed_weekdays",
                table: "places",
                sql: "closed_weekdays <= 126");

            migrationBuilder.AddCheckConstraint(
                name: "CK_places_hours",
                table: "places",
                sql: "(opens_at IS NULL AND closes_at IS NULL) OR (opens_at IS NOT NULL AND closes_at IS NOT NULL AND closes_at > opens_at)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_partners_tours",
                table: "partners",
                sql: "tour_notice_hours BETWEEN 0 AND 720 AND tours_per_day BETWEEN 1 AND 5");

            migrationBuilder.CreateIndex(
                name: "IX_partner_requests_departure_id",
                table: "partner_requests",
                column: "departure_id");

            migrationBuilder.CreateIndex(
                name: "IX_partner_requests_tour_id",
                table: "partner_requests",
                column: "tour_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_listings_kind",
                table: "listings",
                sql: "[kind] IN ('menu_item', 'activity', 'offer', 'guide_place', 'tour', 'service')");

            migrationBuilder.CreateIndex(
                name: "UX_tour_departures_one_open",
                table: "tour_departures",
                columns: new[] { "tour_id", "starts_on", "start_time" },
                unique: true,
                filter: "[status] = 'open'");

            migrationBuilder.CreateIndex(
                name: "IX_tour_packages_listing_id_partner_id",
                table: "tour_packages",
                columns: new[] { "listing_id", "partner_id" });

            migrationBuilder.CreateIndex(
                name: "IX_tour_packages_partner_id",
                table: "tour_packages",
                column: "partner_id");

            migrationBuilder.CreateIndex(
                name: "IX_tour_stops_place_id",
                table: "tour_stops",
                column: "place_id");

            migrationBuilder.CreateIndex(
                name: "UQ_tour_stops_tour_id_place_id",
                table: "tour_stops",
                columns: new[] { "tour_id", "place_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_partner_requests_departure_id",
                table: "partner_requests",
                column: "departure_id",
                principalTable: "tour_departures",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_partner_requests_tour_id",
                table: "partner_requests",
                column: "tour_id",
                principalTable: "tour_packages",
                principalColumn: "listing_id");

            migrationBuilder.AddForeignKey(
                name: "FK_recommendations_departure_id",
                table: "recommendations",
                column: "departure_id",
                principalTable: "tour_departures",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_recommendations_tour_id",
                table: "recommendations",
                column: "tour_id",
                principalTable: "tour_packages",
                principalColumn: "listing_id");

            migrationBuilder.AddForeignKey(
                name: "FK_rooms_self_guided_by",
                table: "rooms",
                column: "self_guided_by",
                principalTable: "users",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_partner_requests_departure_id",
                table: "partner_requests");

            migrationBuilder.DropForeignKey(
                name: "FK_partner_requests_tour_id",
                table: "partner_requests");

            migrationBuilder.DropForeignKey(
                name: "FK_recommendations_departure_id",
                table: "recommendations");

            migrationBuilder.DropForeignKey(
                name: "FK_recommendations_tour_id",
                table: "recommendations");

            migrationBuilder.DropForeignKey(
                name: "FK_rooms_self_guided_by",
                table: "rooms");

            migrationBuilder.DropTable(
                name: "tour_departures");

            migrationBuilder.DropTable(
                name: "tour_stops");

            migrationBuilder.DropTable(
                name: "tour_packages");

            migrationBuilder.DropIndex(
                name: "IX_rooms_self_guided_by",
                table: "rooms");

            migrationBuilder.DropCheckConstraint(
                name: "CK_rooms_self_guided",
                table: "rooms");

            migrationBuilder.DropIndex(
                name: "IX_recommendations_departure_id",
                table: "recommendations");

            migrationBuilder.DropIndex(
                name: "IX_recommendations_tour_id",
                table: "recommendations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_places_closed_weekdays",
                table: "places");

            migrationBuilder.DropCheckConstraint(
                name: "CK_places_hours",
                table: "places");

            migrationBuilder.DropCheckConstraint(
                name: "CK_partners_tours",
                table: "partners");

            migrationBuilder.DropIndex(
                name: "IX_partner_requests_departure_id",
                table: "partner_requests");

            migrationBuilder.DropIndex(
                name: "IX_partner_requests_tour_id",
                table: "partner_requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_listings_kind",
                table: "listings");

            migrationBuilder.DropColumn(
                name: "self_guided_at",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "self_guided_by",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "departure_id",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "tour_id",
                table: "recommendations");

            migrationBuilder.DropColumn(
                name: "closed_weekdays",
                table: "places");

            migrationBuilder.DropColumn(
                name: "closes_at",
                table: "places");

            migrationBuilder.DropColumn(
                name: "opens_at",
                table: "places");

            migrationBuilder.DropColumn(
                name: "tour_notice_hours",
                table: "partners");

            migrationBuilder.DropColumn(
                name: "tours_per_day",
                table: "partners");

            migrationBuilder.DropColumn(
                name: "departure_id",
                table: "partner_requests");

            migrationBuilder.DropColumn(
                name: "tour_id",
                table: "partner_requests");

            migrationBuilder.AddColumn<bool>(
                name: "wants_guide",
                table: "preferences",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_listings_kind",
                table: "listings",
                sql: "[kind] IN ('menu_item', 'activity', 'offer', 'guide_place', 'service')");
        }
    }
}
