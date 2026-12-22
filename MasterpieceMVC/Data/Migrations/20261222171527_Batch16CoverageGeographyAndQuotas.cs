using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class Batch16CoverageGeographyAndQuotas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "origin_latitude",
                table: "preferences",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "origin_longitude",
                table: "preferences",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "service_city_ids_json",
                table: "partners",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "mail_quota_buckets",
                columns: table => new
                {
                    key = table.Column<string>(type: "varchar(80)", unicode: false, maxLength: 80, nullable: false),
                    expires_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    used = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mail_quota_buckets", x => x.key);
                });

            migrationBuilder.CreateIndex(
                name: "IX_mail_quota_buckets_expires_at",
                table: "mail_quota_buckets",
                column: "expires_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mail_quota_buckets");

            migrationBuilder.DropColumn(
                name: "origin_latitude",
                table: "preferences");

            migrationBuilder.DropColumn(
                name: "origin_longitude",
                table: "preferences");

            migrationBuilder.DropColumn(
                name: "service_city_ids_json",
                table: "partners");
        }
    }
}
