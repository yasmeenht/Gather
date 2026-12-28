using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Accounts;

/// <summary>Use current Identity membership for privileged operations, including when a cookie is stale.</summary>
public static class AccountRoles
{
    public static IQueryable<int> AdministratorIds(GatherDbContext db) =>
        from membership in db.UserRoles
        join role in db.Roles on membership.RoleId equals role.Id
        where role.Name == AppRoles.Admin
        select membership.UserId;

    public static Task<bool> IsAdministratorAsync(GatherDbContext db, int userId, CancellationToken ct = default) =>
        AdministratorIds(db).ContainsAsync(userId, ct);

    /// <summary>The account of an approved business. It runs a workspace, so it never plans or joins a Gather itself.</summary>
    public static Task<bool> IsBusinessAsync(GatherDbContext db, int userId, CancellationToken ct = default) =>
        db.Partners.AnyAsync(partner => partner.OwnerId == userId, ct);

    /// <summary>Only personal accounts take part in Gathers: no administrators and no businesses.</summary>
    public static async Task<bool> MayPlanAsync(GatherDbContext db, int userId, CancellationToken ct = default) =>
        !await IsAdministratorAsync(db, userId, ct) && !await IsBusinessAsync(db, userId, ct);

    public static Task<bool> IsActiveAdministratorAsync(GatherDbContext db, int userId, CancellationToken ct = default)
    {
        var admins = AdministratorIds(db);
        return db.Users.AnyAsync(user => user.Id == userId && user.Status == UserStatuses.Active &&
            user.EmailConfirmed && admins.Contains(user.Id), ct);
    }
}
