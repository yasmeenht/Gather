using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MasterpieceMVC.Tests;

/// <summary>Old "declined" rows get their real cause only where the database still proves it.</summary>
public class RequestHistoryLocalDbTests
{
    [Fact]
    public async Task MigrationCorrectsOnlyProvenCausesAndCanBeUndone()
    {
        var instance = Environment.GetEnvironmentVariable("GATHER_TEST_LOCALDB_INSTANCE") ?? "MSSQLLocalDB";
        await using var db = new GatherDbContext(new DbContextOptionsBuilder<GatherDbContext>().UseSqlServer(
            $@"Server=(localdb)\{instance};Database=Gather_Tests_{Guid.NewGuid():N};Integrated Security=True;TrustServerCertificate=True").Options);
        var migrator = db.GetService<IMigrator>();
        try
        {
            await migrator.MigrateAsync("WeeklyDigestPreferences");
            // Written with SQL: the classes already know columns and tables this older database does not have.
            await db.Database.ExecuteSqlRawAsync("""
                INSERT users (full_name, email, user_name, status, email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count, created_at)
                VALUES (N'Owner', 'o@example.test', 'o@example.test', 'active', 1, 0, 0, 0, 0, SYSUTCDATETIME());
                DECLARE @user int = SCOPE_IDENTITY();
                INSERT partner_applications (user_id, partner_type, status, city_id, owner_name, business_name, email, phone, answers, consented_at, reviewed_by, reviewed_at, area, map_url)
                VALUES (@user, 'restaurant', 'approved', 1, N'Owner', N'Cafe', 'o@example.test', '0790000000', '{{}}', SYSUTCDATETIME(), @user, SYSUTCDATETIME(), N'Area', 'https://example.test');
                INSERT partners (owner_id, application_id, partner_type, city_id, name, email, phone) VALUES (@user, SCOPE_IDENTITY(), 'restaurant', 1, N'Cafe', 'o@example.test', '0790000000');
                DECLARE @partner int = SCOPE_IDENTITY(), @i int = 0, @room int;
                WHILE @i < 4 BEGIN
                    INSERT rooms (created_by, join_code, name, gather_type, stage, start_date, end_date) VALUES (@user, CONCAT('code', @i), N'Room', 'restaurant', 'final', '2027-01-10', '2027-01-10');
                    SET @room = SCOPE_IDENTITY();
                    INSERT partner_requests (room_id, partner_id, requested_by, status, requested_date, group_size, total_budget)
                    VALUES (@room, @partner, @user, IIF(@i = 3, 'confirmed', 'declined'), '2027-01-10', 3, 30);
                    IF @i IN (0, 1) INSERT notifications (user_id, kind, request_id, title) VALUES (@user, 'request_status', SCOPE_IDENTITY(),
                        IIF(@i = 0, N'Reservation request withdrawn', N'Another offer was accepted'));
                    SET @i += 1;
                END
                """);

            await migrator.MigrateAsync();
            Assert.Equal(["withdrawn", "closed", "declined", "confirmed"],
                await db.PartnerRequests.OrderBy(row => row.Id).Select(row => row.Status).ToListAsync());
            Assert.Equal(4, await db.RequestEvents.CountAsync(row => row.Kind == "created"));
            Assert.Equal(4, await db.RequestEvents.CountAsync(row => row.Kind == "imported" && row.ActorId == null));

            // A group may ask again once its request has ended, but never has two live requests with one partner.
            const string askAgain = """
                INSERT partner_requests (room_id, partner_id, requested_by, requested_date, group_size, total_budget)
                SELECT TOP 1 room_id, partner_id, requested_by, requested_date, 3, 30 FROM partner_requests WHERE status = 'withdrawn'
                """;
            await db.Database.ExecuteSqlRawAsync(askAgain);
            await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.ExecuteSqlRawAsync(askAgain));

            await migrator.MigrateAsync("WeeklyDigestPreferences");
            Assert.Equal(3, await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM partner_requests WHERE status = 'declined'").SingleAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
