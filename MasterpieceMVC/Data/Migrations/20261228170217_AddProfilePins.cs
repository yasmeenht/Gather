using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProfilePins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "pinned_at",
                table: "room_members",
                type: "datetime2(0)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "pinned_at",
                table: "room_members");
        }
    }
}
