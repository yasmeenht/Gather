using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class SessionCancellation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "cancel_reason",
                table: "activity_sessions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "cancelled_at",
                table: "activity_sessions",
                type: "datetime2(0)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "replacement_session_id",
                table: "activity_sessions",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_activity_sessions_replacement_session_id",
                table: "activity_sessions",
                column: "replacement_session_id");

            migrationBuilder.AddForeignKey(
                name: "FK_activity_sessions_replacement_session_id",
                table: "activity_sessions",
                column: "replacement_session_id",
                principalTable: "activity_sessions",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_activity_sessions_replacement_session_id",
                table: "activity_sessions");

            migrationBuilder.DropIndex(
                name: "IX_activity_sessions_replacement_session_id",
                table: "activity_sessions");

            migrationBuilder.DropColumn(
                name: "cancel_reason",
                table: "activity_sessions");

            migrationBuilder.DropColumn(
                name: "cancelled_at",
                table: "activity_sessions");

            migrationBuilder.DropColumn(
                name: "replacement_session_id",
                table: "activity_sessions");
        }
    }
}
