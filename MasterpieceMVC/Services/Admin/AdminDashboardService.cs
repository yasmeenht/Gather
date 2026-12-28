using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Admin;

/// <summary>One of the newest rooms, with who made it and how far it is.</summary>
public sealed record AdminRecentRoom(string Name, string Status, string Type, string Stage, string Host, DateTime CreatedAt);

/// <summary>Seven days, with what was new in them.</summary>
public sealed record AdminWeek(DateOnly From, int Rooms, int Users);
public sealed record AdminPartnerCount(string Type, int Live);
public sealed record AdminDashboardData(IReadOnlyDictionary<string, int> UsersByStatus, IReadOnlyDictionary<string, int> RoomsByStage,
    int OpenReports, int PendingApplications, int PendingSubscriptions, IReadOnlyDictionary<string, int> ActivePerPlan,
    IReadOnlyList<AdminRecentRoom> RecentRooms)
{
    /// <summary>The last twelve weeks, oldest first. The last one ends today.</summary>
    public IReadOnlyList<AdminWeek> Weeks { get; init; } = [];
    public IReadOnlyList<AdminPartnerCount> Partners { get; init; } = [];
}

/// <summary>What waits for an administrator: the numbers in the menu.</summary>
public sealed record AdminWaiting(int Reports, int Applications, int Subscriptions);

public class AdminDashboardService(GatherDbContext db)
{
    public async Task<AdminWaiting> WaitingAsync(CancellationToken ct) => new(
        await db.Reports.CountAsync(r => r.Status == "open", ct),
        await db.PartnerApplications.CountAsync(a => a.Status == "pending", ct),
        await db.PartnerSubscriptions.CountAsync(s => s.Status == "pending", ct));

    public async Task<AdminDashboardData> GetAsync(CancellationToken ct)
    {
        var users = await db.Users.AsNoTracking().GroupBy(u => u.Status == "active" && !u.EmailConfirmed ? "unverified" : u.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Status, g => g.Count, ct);
        var rooms = await db.Rooms.AsNoTracking().GroupBy(r => r.Stage)
            .Select(g => new { Stage = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Stage, g => g.Count, ct);
        var waiting = await WaitingAsync(ct);
        var planCounts = await SubscriptionStats.ActivePerPlan(db.PartnerSubscriptions.AsNoTracking(), PartnerVisibility.AmmanToday()).ToListAsync(ct);
        var recent = await db.Rooms.AsNoTracking().OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id).Take(5)
            .Select(r => new AdminRecentRoom(r.Name, r.Moderation == "active" ? "Active" : "Suspended", r.GatherType, r.Stage,
                r.RoomMembers.Where(m => m.Role == "manager").Select(m => m.User!.FullName).FirstOrDefault() ?? "", r.CreatedAt)).ToListAsync(ct);
        return new(users, rooms, waiting.Reports, waiting.Applications, waiting.Subscriptions, SubscriptionStats.WithAllPlans(planCounts), recent)
        {
            Weeks = await WeeksAsync(ct),
            Partners = await db.Partners.AsNoTracking().Where(PartnerVisibility.IsVisible(PartnerVisibility.AmmanToday())).GroupBy(p => p.PartnerType)
                .Select(g => new AdminPartnerCount(g.Key, g.Count())).ToListAsync(ct)
        };
    }

    private async Task<List<AdminWeek>> WeeksAsync(CancellationToken ct)
    {
        const int weeks = 12;
        var first = PartnerVisibility.AmmanToday().AddDays(1 - 7 * weeks);
        var since = first.ToDateTime(TimeOnly.MinValue);
        var rooms = await db.Rooms.AsNoTracking().Where(r => r.CreatedAt >= since).GroupBy(r => r.CreatedAt.Date).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var users = await db.Users.AsNoTracking().Where(u => u.CreatedAt >= since).GroupBy(u => u.CreatedAt.Date).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        return Enumerable.Range(0, weeks).Select(week =>
        {
            DateTime from = since.AddDays(7 * week), until = from.AddDays(7);
            return new AdminWeek(DateOnly.FromDateTime(from), rooms.Where(day => day.Key >= from && day.Key < until).Sum(day => day.Count),
                users.Where(day => day.Key >= from && day.Key < until).Sum(day => day.Count));
        }).ToList();
    }
}
