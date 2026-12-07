using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class EventManagerProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_gallery_photos_one_owner",
                table: "gallery_photos");

            migrationBuilder.AddColumn<int>(
                name: "event_package_id",
                table: "gallery_photos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "partner_event_id",
                table: "gallery_photos",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "event_features",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    price = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    unit = table.Column<string>(type: "varchar(20)", nullable: false),
                    is_hidden = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_features", x => x.id);
                    table.CheckConstraint("CK_event_features_price", "price > 0");
                    table.CheckConstraint("CK_event_features_unit", "unit IN ('per_event', 'per_guest')");
                    table.ForeignKey(
                        name: "FK_event_features_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "event_packages",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    included = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    price = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    sort_order = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    is_hidden = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_event_packages", x => x.id);
                    table.CheckConstraint("CK_event_packages_price", "price > 0");
                    table.ForeignKey(
                        name: "FK_event_packages_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "partner_events",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    held_on = table.Column<DateOnly>(type: "date", nullable: false),
                    description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partner_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_partner_events_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_gallery_photos_event_package_id",
                table: "gallery_photos",
                column: "event_package_id");

            migrationBuilder.CreateIndex(
                name: "IX_gallery_photos_partner_event_id",
                table: "gallery_photos",
                column: "partner_event_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_gallery_photos_one_owner",
                table: "gallery_photos",
                sql: "(CASE WHEN place_id IS NULL THEN 0 ELSE 1 END + CASE WHEN partner_id IS NULL THEN 0 ELSE 1 END + CASE WHEN partner_event_id IS NULL THEN 0 ELSE 1 END + CASE WHEN event_package_id IS NULL THEN 0 ELSE 1 END) = 1");

            migrationBuilder.CreateIndex(
                name: "IX_event_features_partner_id",
                table: "event_features",
                column: "partner_id");

            migrationBuilder.CreateIndex(
                name: "IX_event_packages_partner_id",
                table: "event_packages",
                column: "partner_id");

            migrationBuilder.CreateIndex(
                name: "IX_partner_events_partner_id",
                table: "partner_events",
                column: "partner_id");

            migrationBuilder.AddForeignKey(
                name: "FK_gallery_photos_event_package_id",
                table: "gallery_photos",
                column: "event_package_id",
                principalTable: "event_packages",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_gallery_photos_partner_event_id",
                table: "gallery_photos",
                column: "partner_event_id",
                principalTable: "partner_events",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Preserve uploaded images in the owning partner's general gallery on downgrade.
            migrationBuilder.Sql("""
                UPDATE photo
                SET partner_id = COALESCE(package.partner_id, past_event.partner_id),
                    event_package_id = NULL, partner_event_id = NULL, is_cover = 0
                FROM gallery_photos AS photo
                LEFT JOIN event_packages AS package ON package.id = photo.event_package_id
                LEFT JOIN partner_events AS past_event ON past_event.id = photo.partner_event_id
                WHERE photo.event_package_id IS NOT NULL OR photo.partner_event_id IS NOT NULL;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_gallery_photos_event_package_id",
                table: "gallery_photos");

            migrationBuilder.DropForeignKey(
                name: "FK_gallery_photos_partner_event_id",
                table: "gallery_photos");

            migrationBuilder.DropTable(
                name: "event_features");

            migrationBuilder.DropTable(
                name: "event_packages");

            migrationBuilder.DropTable(
                name: "partner_events");

            migrationBuilder.DropIndex(
                name: "IX_gallery_photos_event_package_id",
                table: "gallery_photos");

            migrationBuilder.DropIndex(
                name: "IX_gallery_photos_partner_event_id",
                table: "gallery_photos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_gallery_photos_one_owner",
                table: "gallery_photos");

            migrationBuilder.DropColumn(
                name: "event_package_id",
                table: "gallery_photos");

            migrationBuilder.DropColumn(
                name: "partner_event_id",
                table: "gallery_photos");

            migrationBuilder.AddCheckConstraint(
                name: "CK_gallery_photos_one_owner",
                table: "gallery_photos",
                sql: "(place_id IS NULL AND partner_id IS NOT NULL) OR (place_id IS NOT NULL AND partner_id IS NULL)");
        }
    }
}
