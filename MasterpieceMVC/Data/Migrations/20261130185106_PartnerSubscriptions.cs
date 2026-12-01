using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class PartnerSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_users_plan_code",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "CK_site_settings_plans",
                table: "site_settings");

            migrationBuilder.DropColumn(
                name: "plan_code",
                table: "users");

            migrationBuilder.DropColumn(
                name: "plus_interest_at",
                table: "users");

            migrationBuilder.DropColumn(
                name: "plus_until",
                table: "users");

            migrationBuilder.DropColumn(
                name: "free_room_limit",
                table: "site_settings");

            migrationBuilder.DropColumn(
                name: "plus_price",
                table: "site_settings");

            migrationBuilder.AddColumn<decimal>(
                name: "partner_monthly_price",
                table: "site_settings",
                type: "decimal(10,2)",
                nullable: false,
                defaultValue: 15m);

            migrationBuilder.AddColumn<decimal>(
                name: "partner_yearly_price",
                table: "site_settings",
                type: "decimal(10,2)",
                nullable: false,
                defaultValue: 150m);

            migrationBuilder.CreateTable(
                name: "partner_subscriptions",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    partner_id = table.Column<int>(type: "int", nullable: false),
                    plan_code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    price = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    payment_reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, defaultValue: "pending"),
                    reason = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: true),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: true),
                    ends_on = table.Column<DateOnly>(type: "date", nullable: true),
                    reviewed_by = table.Column<int>(type: "int", nullable: true),
                    reviewed_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partner_subscriptions", x => x.id);
                    table.CheckConstraint("CK_partner_subscriptions_payment", "(plan_code = 'trial' AND price = 0) OR (plan_code <> 'trial' AND price > 0 AND payment_reference IS NOT NULL)");
                    table.CheckConstraint("CK_partner_subscriptions_period", "(status = 'active' AND starts_on IS NOT NULL AND ends_on IS NOT NULL AND ends_on >= starts_on) OR (status <> 'active' AND starts_on IS NULL AND ends_on IS NULL)");
                    table.CheckConstraint("CK_partner_subscriptions_plan_code", "[plan_code] IN ('trial', 'monthly', 'yearly')");
                    table.CheckConstraint("CK_partner_subscriptions_reject_reason", "status <> 'rejected' OR reason IS NOT NULL");
                    table.CheckConstraint("CK_partner_subscriptions_reviewed", "status = 'pending' OR (reviewed_by IS NOT NULL AND reviewed_at IS NOT NULL)");
                    table.CheckConstraint("CK_partner_subscriptions_status", "[status] IN ('pending', 'active', 'rejected')");
                    table.ForeignKey(
                        name: "FK_partner_subscriptions_partner_id",
                        column: x => x.partner_id,
                        principalTable: "partners",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_partner_subscriptions_reviewed_by",
                        column: x => x.reviewed_by,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.UpdateData(
                table: "site_settings",
                keyColumn: "settings_id",
                keyValue: (byte)1,
                columns: new[] { "partner_monthly_price", "partner_yearly_price" },
                values: new object[] { 15m, 150m });

            migrationBuilder.AddCheckConstraint(
                name: "CK_site_settings_prices",
                table: "site_settings",
                sql: "partner_monthly_price > 0 AND partner_yearly_price > 0");

            migrationBuilder.CreateIndex(
                name: "IX_partner_subscriptions_partner_id_ends_on",
                table: "partner_subscriptions",
                columns: new[] { "partner_id", "ends_on" });

            migrationBuilder.CreateIndex(
                name: "IX_partner_subscriptions_reviewed_by",
                table: "partner_subscriptions",
                column: "reviewed_by");

            migrationBuilder.CreateIndex(
                name: "IX_partner_subscriptions_status",
                table: "partner_subscriptions",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "UX_partner_subscriptions_one_pending",
                table: "partner_subscriptions",
                column: "partner_id",
                unique: true,
                filter: "status = 'pending'");

            migrationBuilder.CreateIndex(
                name: "UX_partner_subscriptions_one_trial",
                table: "partner_subscriptions",
                column: "partner_id",
                unique: true,
                filter: "plan_code = 'trial' AND status <> 'rejected'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "partner_subscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_site_settings_prices",
                table: "site_settings");

            migrationBuilder.DropColumn(
                name: "partner_monthly_price",
                table: "site_settings");

            migrationBuilder.DropColumn(
                name: "partner_yearly_price",
                table: "site_settings");

            migrationBuilder.AddColumn<string>(
                name: "plan_code",
                table: "users",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "free");

            migrationBuilder.AddColumn<DateTime>(
                name: "plus_interest_at",
                table: "users",
                type: "datetime2(0)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "plus_until",
                table: "users",
                type: "datetime2(0)",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "free_room_limit",
                table: "site_settings",
                type: "smallint",
                nullable: false,
                defaultValue: (short)2);

            migrationBuilder.AddColumn<decimal>(
                name: "plus_price",
                table: "site_settings",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "site_settings",
                keyColumn: "settings_id",
                keyValue: (byte)1,
                columns: new[] { "free_room_limit", "plus_price" },
                values: new object[] { (short)2, null });

            migrationBuilder.AddCheckConstraint(
                name: "CK_users_plan_code",
                table: "users",
                sql: "[plan_code] IN ('free', 'plus')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_site_settings_plans",
                table: "site_settings",
                sql: "free_room_limit >= 0 AND (plus_price IS NULL OR plus_price >= 0)");
        }
    }
}
