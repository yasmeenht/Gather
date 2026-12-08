using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Admin;

public sealed record AdminRecentRoom(string Name, string Status);
public sealed record AdminDashboardData(IReadOnlyDictionary<string, int> UsersByStatus, IReadOnlyDictionary<string, int> RoomsByStage,
    int OpenReports, int PendingApplications, int PendingSubscriptions, IReadOnlyDictionary<string, int> ActivePerPlan,
    IReadOnlyList<AdminRecentRoom> RecentRooms);

public class AdminDashboardService(GatherDbContext db)
{
    public async Task<AdminDashboardData> GetAsync(CancellationToken ct)
    {
        var users = await db.Users.AsNoTracking().GroupBy(u => u.Status == "active" && !u.EmailConfirmed ? "unverified" : u.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Status, g => g.Count, ct);
        var rooms = await db.Rooms.AsNoTracking().GroupBy(r => r.Stage)
            .Select(g => new { Stage = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Stage, g => g.Count, ct);
        var reports = await db.Reports.CountAsync(r => r.Status == "open", ct);
        var applications = await db.PartnerApplications.CountAsync(a => a.Status == "pending", ct);
        var subscriptions = await db.PartnerSubscriptions.CountAsync(s => s.Status == "pending", ct);
        var planCounts = await SubscriptionStats.ActivePerPlan(db.PartnerSubscriptions.AsNoTracking(), PartnerVisibility.AmmanToday()).ToListAsync(ct);
        var recent = await db.Rooms.AsNoTracking().OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id).Take(5)
            .Select(r => new AdminRecentRoom(r.Name, r.Moderation == "active" ? "Active" : "Suspended")).ToListAsync(ct);
        return new(users, rooms, reports, applications, subscriptions, SubscriptionStats.WithAllPlans(planCounts), recent);
    }
}
