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

    public static Task<bool> IsActiveAdministratorAsync(GatherDbContext db, int userId, CancellationToken ct = default)
    {
        var admins = AdministratorIds(db);
        return db.Users.AnyAsync(user => user.Id == userId && user.Status == UserStatuses.Active &&
            user.EmailConfirmed && admins.Contains(user.Id), ct);
    }
}
