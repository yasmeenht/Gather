using MasterpieceMVC.Services.Accounts;
using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Admin;

public class AdminUserService(GatherDbContext db, UserManager<ApplicationUser> userManager, ILogger<AdminUserService>? logger = null)
{
    private sealed record UserSummary(int Id, string Name, string Email, DateTime CreatedAt, int Rooms, string Status, bool Partner)
    {
        public AdminUserRow ToRow() => new(Id, Name, Email, Id % 6,
            CreatedAt.ToString("MMM yyyy", CultureInfo.InvariantCulture), Rooms, AdminPaging.Label(Status), Partner ? "Partner" : "Member");
    }

    private IQueryable<UserSummary> Summaries(IQueryable<ApplicationUser> users) => users.Select(user =>
        new UserSummary(user.Id, user.FullName, user.Email!, user.CreatedAt,
            db.Rooms.Count(room => room.CreatedBy == user.Id),
            user.Status == "active" && !user.EmailConfirmed ? "unverified" : user.Status,
            db.Partners.Any(partner => partner.OwnerId == user.Id)));

    public async Task<AdminPage<AdminUserRow>> ListAsync(string? q, string? status, int page, int size, CancellationToken ct)
    {
        var users = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            users = users.Where(user => user.FullName.Contains(term) || user.Email!.Contains(term));
        }

        var filter = status?.Trim().ToLowerInvariant();
        users = filter switch
        {
            "unverified" => users.Where(user => !user.EmailConfirmed),
            "active" => users.Where(user => user.Status == "active" && user.EmailConfirmed),
            "inactive" or "suspended" => users.Where(user => user.Status == filter),
            _ => users
        };

        var paging = await AdminPaging.CountAsync(users, page, size, ct);
        var rows = await Summaries(users.OrderByDescending(user => user.CreatedAt).ThenBy(user => user.Id)
            .Skip((paging.Page - 1) * paging.Size).Take(paging.Size)).ToListAsync(ct);
        return new(paging.Total, paging.Page, paging.Size, rows.Select(user => user.ToRow()).ToList());
    }

    public async Task<AdminUserDetails?> FindAsync(int id, CancellationToken ct)
    {
        var users = db.Users.AsNoTracking().Where(user => user.Id == id);
        var user = await Summaries(users).SingleOrDefaultAsync(ct);
        if (user is null) return null;
        var reason = await users.Select(item => item.StatusReason).SingleOrDefaultAsync(ct);
        return new(user.ToRow(), reason);
    }

    public async Task<AdminDecision> ChangeStatusAsync(int id, int actorId, AdminStatusInput input, CancellationToken ct)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, actorId, ct)) return new(403);
        if (id == actorId) return new(400, "You can't change your own account.");
        var status = input.Status?.Trim().ToLowerInvariant();
        if (status is not ("active" or "inactive" or "suspended")) return new(400, "Choose a valid account status.");
        var reason = input.Reason?.Trim();
        if (status != "active" && (reason is null || reason.Length is < 3 or > 300))
            return new(400, "Enter a reason between 3 and 300 characters.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serialize status changes so two administrators cannot both remove the other.
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @lockResult int;
            EXEC @lockResult = sys.sp_getapplock @Resource = N'Gather.AdminUserStatus',
                @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
            IF @lockResult < 0 THROW 50003, 'Could not lock account moderation.', 1;
            """, ct);

        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (user is null) return new(404);

        if (status != "active")
        {
            var admins = from account in db.Users
                         join member in db.UserRoles on account.Id equals member.UserId
                         join role in db.Roles on member.RoleId equals role.Id
                         where role.Name == AppRoles.Admin && account.Status == "active"
                         select account.Id;
            if (await admins.AnyAsync(active => active == id, ct) && !await admins.AnyAsync(active => active != id, ct))
                return new(400, "Gather needs at least one active admin.");

        }

        user.Status = status;
        user.StatusReason = status == "active" ? null : reason;
        user.StatusChangedAt = DateTime.UtcNow;
        var result = await userManager.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
            return new(400, result.Errors.FirstOrDefault()?.Description ?? "The account could not be updated.");

        await transaction.CommitAsync(ct);
        logger?.LogInformation("Administrator {ActorId} set user {UserId} to {Status}.", actorId, id, status);
        return new(204);
    }
}
