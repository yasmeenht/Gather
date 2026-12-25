using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class RestaurantSeatsAndOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "gather_seats",
                table: "partners",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "visit_minutes",
                table: "partners",
                type: "smallint",
                nullable: false,
                defaultValue: (short)120);

            migrationBuilder.AddColumn<byte>(
                name: "discount_percent",
                table: "partner_requests",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "discount_title",
                table: "partner_requests",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "unit_price",
                table: "partner_requests",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "visit_minutes",
                table: "partner_requests",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "days",
                table: "group_offers",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)127);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "from_time",
                table: "group_offers",
                type: "time(0)",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "min_group",
                table: "group_offers",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "terms_checked",
                table: "group_offers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "to_time",
                table: "group_offers",
                type: "time(0)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "partner_seat_windows",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    days = table.Column<byte>(type: "tinyint", nullable: false),
                    from_time = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    to_time = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    seats = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partner_seat_windows", x => x.id);
                    table.CheckConstraint("CK_partner_seat_windows_days", "days BETWEEN 1 AND 127");
                    table.CheckConstraint("CK_partner_seat_windows_seats", "seats >= 0");
                    table.CheckConstraint("CK_partner_seat_windows_times", "from_time <> to_time");
                    table.ForeignKey(
                        name: "FK_partner_seat_windows_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_partners_gather_seats",
                table: "partners",
                sql: "gather_seats >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_partners_visit",
                table: "partners",
                sql: "visit_minutes BETWEEN 30 AND 480");

            migrationBuilder.AddCheckConstraint(
                name: "CK_group_offers_days",
                table: "group_offers",
                sql: "days BETWEEN 1 AND 127");

            migrationBuilder.AddCheckConstraint(
                name: "CK_group_offers_min_group",
                table: "group_offers",
                sql: "min_group IS NULL OR min_group >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_group_offers_times",
                table: "group_offers",
                sql: "(from_time IS NULL AND to_time IS NULL) OR (from_time IS NOT NULL AND to_time IS NOT NULL AND from_time <> to_time)");

            migrationBuilder.CreateIndex(
                name: "IX_partner_seat_windows_partner_id",
                table: "partner_seat_windows",
                column: "partner_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "partner_seat_windows");

            migrationBuilder.DropCheckConstraint(
                name: "CK_partners_gather_seats",
                table: "partners");

            migrationBuilder.DropCheckConstraint(
                name: "CK_partners_visit",
                table: "partners");

            migrationBuilder.DropCheckConstraint(
                name: "CK_group_offers_days",
                table: "group_offers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_group_offers_min_group",
                table: "group_offers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_group_offers_times",
                table: "group_offers");

            migrationBuilder.DropColumn(
                name: "gather_seats",
                table: "partners");

            migrationBuilder.DropColumn(
                name: "visit_minutes",
                table: "partners");

            migrationBuilder.DropColumn(
                name: "discount_percent",
                table: "partner_requests");

            migrationBuilder.DropColumn(
                name: "discount_title",
                table: "partner_requests");

            migrationBuilder.DropColumn(
                name: "unit_price",
                table: "partner_requests");

            migrationBuilder.DropColumn(
                name: "visit_minutes",
                table: "partner_requests");

            migrationBuilder.DropColumn(
                name: "days",
                table: "group_offers");

            migrationBuilder.DropColumn(
                name: "from_time",
                table: "group_offers");

            migrationBuilder.DropColumn(
                name: "min_group",
                table: "group_offers");

            migrationBuilder.DropColumn(
                name: "terms_checked",
                table: "group_offers");

            migrationBuilder.DropColumn(
                name: "to_time",
                table: "group_offers");
        }
    }
}
