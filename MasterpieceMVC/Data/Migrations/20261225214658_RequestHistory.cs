using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MasterpieceMVC.Data.Migrations
{
    /// <inheritdoc />
    public partial class RequestHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_partner_requests_one_live",
                table: "partner_requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_partner_requests_status",
                table: "partner_requests");

            migrationBuilder.CreateTable(
                name: "request_events",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    request_id = table.Column<int>(type: "int", nullable: false),
                    kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    from_status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    to_status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    actor_id = table.Column<int>(type: "int", nullable: true),
                    side = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_request_events", x => x.id);
                    table.CheckConstraint("CK_request_events_kind", "[kind] IN ('created', 'status', 'offer', 'imported')");
                    table.CheckConstraint("CK_request_events_side", "[side] IN ('group', 'partner', 'system')");
                    table.CheckConstraint("CK_request_events_status", "to_status IN ('new', 'in_progress', 'confirmed', 'declined', 'withdrawn', 'cancelled', 'expired', 'closed') AND (from_status IS NULL OR from_status IN ('new', 'in_progress', 'confirmed', 'declined', 'withdrawn', 'cancelled', 'expired', 'closed'))");
                    table.ForeignKey(
                        name: "FK_request_events_actor_id",
                        column: x => x.actor_id,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_request_events_request_id",
                        column: x => x.request_id,
                        principalTable: "partner_requests",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "UX_partner_requests_one_live",
                table: "partner_requests",
                columns: new[] { "room_id", "partner_id" },
                unique: true,
                filter: "status IN ('new', 'in_progress', 'confirmed')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_partner_requests_status",
                table: "partner_requests",
                sql: "[status] IN ('new', 'in_progress', 'confirmed', 'declined', 'withdrawn', 'cancelled', 'expired', 'closed')");

            migrationBuilder.CreateIndex(
                name: "IX_request_events_actor_id",
                table: "request_events",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_request_events_request_id_created_at",
                table: "request_events",
                columns: new[] { "request_id", "created_at" });

            // "declined" used to mean three things. Only rows with saved proof of the real cause are corrected:
            // the withdrawal notice, the notice about another organiser's offer, or seats that were booked and released.
            migrationBuilder.Sql("""
                UPDATE request SET status = CASE
                    WHEN EXISTS (SELECT 1 FROM notifications n WHERE n.request_id = request.id AND n.title = N'Reservation request withdrawn') THEN 'withdrawn'
                    WHEN EXISTS (SELECT 1 FROM notifications n WHERE n.request_id = request.id AND n.title = N'Another offer was accepted') THEN 'closed'
                    WHEN EXISTS (SELECT 1 FROM session_bookings b WHERE b.request_id = request.id AND b.released_at IS NOT NULL) THEN 'cancelled'
                    ELSE status END
                FROM partner_requests request WHERE request.status = 'declined';
                """);
            // The creation of an old request is known. Its later steps are not, so one line says it was imported.
            migrationBuilder.Sql("""
                INSERT INTO request_events (request_id, kind, to_status, actor_id, side, created_at)
                SELECT id, 'created', 'new', requested_by, 'group', created_at FROM partner_requests;
                INSERT INTO request_events (request_id, kind, to_status, side, created_at)
                SELECT id, 'imported', status, 'system', updated_at FROM partner_requests WHERE status <> 'new';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "request_events");

            migrationBuilder.DropIndex(
                name: "UX_partner_requests_one_live",
                table: "partner_requests");

            migrationBuilder.Sql("UPDATE partner_requests SET status = 'declined' WHERE status IN ('withdrawn', 'cancelled', 'expired', 'closed');");

            migrationBuilder.DropCheckConstraint(
                name: "CK_partner_requests_status",
                table: "partner_requests");

            migrationBuilder.CreateIndex(
                name: "UX_partner_requests_one_live",
                table: "partner_requests",
                columns: new[] { "room_id", "partner_id" },
                unique: true,
                filter: "status <> 'declined'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_partner_requests_status",
                table: "partner_requests",
                sql: "[status] IN ('new', 'in_progress', 'confirmed', 'declined')");
        }
    }
}
