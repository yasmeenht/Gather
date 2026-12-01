using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class LookupIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_room_members_room_id",
                table: "room_members",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "IX_promotions_listing_id",
                table: "promotions",
                column: "listing_id");

            migrationBuilder.CreateIndex(
                name: "IX_photos_album_id",
                table: "photos",
                column: "album_id");

            migrationBuilder.CreateIndex(
                name: "IX_partner_requests_room_id",
                table: "partner_requests",
                column: "room_id");

            migrationBuilder.CreateIndex(
                name: "IX_gallery_photos_partner_id",
                table: "gallery_photos",
                column: "partner_id");

            migrationBuilder.CreateIndex(
                name: "IX_gallery_photos_place_id",
                table: "gallery_photos",
                column: "place_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_room_members_room_id",
                table: "room_members");

            migrationBuilder.DropIndex(
                name: "IX_promotions_listing_id",
                table: "promotions");

            migrationBuilder.DropIndex(
                name: "IX_photos_album_id",
                table: "photos");

            migrationBuilder.DropIndex(
                name: "IX_partner_requests_room_id",
                table: "partner_requests");

            migrationBuilder.DropIndex(
                name: "IX_gallery_photos_partner_id",
                table: "gallery_photos");

            migrationBuilder.DropIndex(
                name: "IX_gallery_photos_place_id",
                table: "gallery_photos");
        }
    }
}
