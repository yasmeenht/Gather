using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdminModerationReasons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "status_changed_at",
                table: "users",
                type: "datetime2(0)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status_reason",
                table: "users",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "moderation_reason",
                table: "rooms",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.Sql("""
                EXEC(N'UPDATE [users] SET [status_reason] = N''Set before Day 8''
                       WHERE [status] = ''suspended'' AND [status_reason] IS NULL;
                       UPDATE [rooms] SET [moderation_reason] = N''Set before Day 8''
                       WHERE [moderation] = ''suspended'' AND [moderation_reason] IS NULL;');
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_users_status_reason",
                table: "users",
                sql: "status <> 'suspended' OR status_reason IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_rooms_moderation_reason",
                table: "rooms",
                sql: "moderation <> 'suspended' OR moderation_reason IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_users_status_reason",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "CK_rooms_moderation_reason",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "status_changed_at",
                table: "users");

            migrationBuilder.DropColumn(
                name: "status_reason",
                table: "users");

            migrationBuilder.DropColumn(
                name: "moderation_reason",
                table: "rooms");
        }
    }
}
