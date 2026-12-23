using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Accounts;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Admin;

public sealed record AdminPartnerRow(int Id, string Name, string Type, string Status, bool Published, string? Reason);
public sealed record AdminListingRow(int Id, string Kind, string Moderation, string? Reason, bool CanRestore, DateTime? ReviewRequestedAt, string? Title);

public sealed class AdminPartnerModeration(GatherDbContext db)
{
    public async Task<AdminPage<AdminPartnerRow>?> ListAsync(int actor, string? q, int page, int size, CancellationToken token)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, actor, token)) return null;
        var query = db.Partners.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(row => row.Name.Contains(term));
        }
        var paging = await AdminPaging.CountAsync(query, page, size, token);
        var rows = await query.OrderBy(row => row.Name).ThenBy(row => row.Id)
            .Skip((paging.Page - 1) * paging.Size).Take(paging.Size)
            .Select(row => new AdminPartnerRow(row.Id, row.Name, row.PartnerType, row.Status, row.IsPublished, row.SuspensionReason))
            .ToListAsync(token);
        return new(paging.Total, paging.Page, paging.Size, rows);
    }

    public async Task<AdminPage<AdminListingRow>?> ListingsAsync(int actor, int partnerId, int page, int size, CancellationToken token)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, actor, token)) return null;
        var query = db.Listings.AsNoTracking().Where(row => row.PartnerId == partnerId);
        var paging = await AdminPaging.CountAsync(query, page, size, token);
        var rows = await query.OrderBy(row => row.Id).Skip((paging.Page - 1) * paging.Size).Take(paging.Size)
            .Select(row => new AdminListingRow(row.Id, row.Kind, row.Moderation, row.HiddenReason, row.Moderation == "hidden" && row.ModeratedBy != null,
                row.ReviewRequestedAt, row.MenuItem != null ? row.MenuItem.Name
                    : row.Activity != null ? row.Activity.Name : row.GroupOffer != null ? row.GroupOffer.Title
                    : row.GuidePlace != null ? row.GuidePlace.Place.Name : null)).ToListAsync(token);
        return new(paging.Total, paging.Page, paging.Size, rows);
    }

    public async Task<AdminDecision> SetStatusAsync(int actor, int id, AdminStatusInput input, CancellationToken token)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, actor, token)) return new(403);
        var reason = input.Reason?.Trim();
        var status = input.Status?.Trim();
        if (status is not ("active" or "suspended") || string.IsNullOrWhiteSpace(reason) || reason.Length > 300)
            return new(400, "Choose a valid status and include a reason of 1 to 300 characters.");

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var partner = await db.Partners.FromSql($"SELECT * FROM partners WITH (UPDLOCK) WHERE id = {id}")
            .SingleOrDefaultAsync(token);
        if (partner is null) return new(404);
        if (partner.Status == status) return new(204);

        partner.Status = status;
        partner.SuspensionReason = status == "suspended" ? reason : null;
        if (status == "suspended") partner.IsPublished = false;
        db.Notifications.Add(new Notification
        {
            PartnerId = id, UserId = partner.OwnerId, ActorId = actor, Kind = "partner_notice",
            Title = status == "suspended" ? "Partner workspace suspended" : "Partner workspace restored",
            Detail = reason
        });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return new(204);
    }

    public Task<AdminDecision> HideListingAsync(int actor, int partnerId, int listingId, string? reason, CancellationToken token) =>
        ModerateListingAsync(actor, partnerId, listingId, reason, restore: false, token);

    public Task<AdminDecision> RestoreListingAsync(int actor, int partnerId, int listingId, string? reason, CancellationToken token) =>
        ModerateListingAsync(actor, partnerId, listingId, reason, restore: true, token);

    private async Task<AdminDecision> ModerateListingAsync(int actor, int partnerId, int listingId, string? suppliedReason,
        bool restore, CancellationToken token)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, actor, token)) return new(403);
        var reason = suppliedReason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 300)
            return new(400, "Enter a reason of 1 to 300 characters.");

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var listing = await db.Listings.FromSql($"SELECT * FROM listings WITH (UPDLOCK) WHERE id = {listingId} AND partner_id = {partnerId}")
            .Include(row => row.Partner).SingleOrDefaultAsync(token);
        if (listing is null) return new(404);
        if (listing.Moderation == (restore ? "visible" : "hidden")) return new(204);
        if (restore && listing.ModeratedBy is null)
            return new(409, "Only listings hidden by moderation can be restored here.");

        listing.Moderation = restore ? "visible" : "hidden";
        listing.HiddenReason = restore ? null : reason;
        listing.ModeratedBy = restore ? null : actor;
        listing.ReviewRequestedAt = null;
        db.Notifications.Add(new Notification
        {
            PartnerId = partnerId, UserId = listing.Partner.OwnerId, ActorId = actor,
            Kind = "partner_notice", Title = restore ? "Listing restored" : "Listing hidden", Detail = reason
        });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return new(204);
    }
}
