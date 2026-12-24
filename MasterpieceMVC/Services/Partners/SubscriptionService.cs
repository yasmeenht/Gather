using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

public sealed record SubscriptionPlanDto(string Id, string Name, string Tag, string Chip, int Months, decimal Price, string Per, string Note);
public sealed record SubscriptionRowDto(int Id, string Plan, decimal Price, string? Reference, string Status,
    DateOnly RequestedOn, DateOnly? StartsOn, DateOnly? EndsOn, string? Reason, string Shown);
public sealed record SubscriptionStateDto(string Status, SubscriptionRowDto? Current, SubscriptionRowDto? Pending,
    SubscriptionRowDto? Last, DateOnly? EndsOn, int DaysLeft, bool CanTry, IReadOnlyList<SubscriptionRowDto> History);
public sealed record PartnerSubscriptionsDto(string Name, string Status, SubscriptionStateDto State,
    IReadOnlyDictionary<string, SubscriptionPlanDto> Plans);
public sealed record AdminSubscriptionDto(int Id, int Owner, string Business, string Type, string Plan, decimal Price,
    string? Reference, string Status, DateOnly RequestedOn, DateOnly? StartsOn, DateOnly? EndsOn, string? Reason);

public sealed class SubscriptionService(GatherDbContext db)
{
    private const string PendingMessage = "You already have a request waiting for Gather.";
    private const string TrialMessage = "The free month is available once, when you have no active subscription.";
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");

    public Task<PartnerPricesViewModel> PricesAsync(CancellationToken token) =>
        db.SiteSettings.Where(row => row.SettingsId == 1)
            .Select(row => new PartnerPricesViewModel(row.PartnerMonthlyPrice, row.PartnerYearlyPrice)).SingleAsync(token);

    public async Task<RoomResult> SavePricesAsync(PartnerPricesViewModel prices, int adminId, CancellationToken token)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, adminId, token)) return RoomResult.Forbidden("Administrator access is required.");
        if (!ValidPrice(prices.PartnerMonthly) || !ValidPrice(prices.PartnerYearly))
            return RoomResult.Invalid("Partner prices must be positive amounts with at most two decimal places.");

        var now = DateTime.UtcNow;
        var changed = await db.SiteSettings.Where(row => row.SettingsId == 1).ExecuteUpdateAsync(update => update
            .SetProperty(row => row.PartnerMonthlyPrice, prices.PartnerMonthly)
            .SetProperty(row => row.PartnerYearlyPrice, prices.PartnerYearly)
            .SetProperty(row => row.UpdatedBy, adminId)
            .SetProperty(row => row.UpdatedAt, now), token);
        return changed == 1 ? RoomResult.Ok : RoomResult.NotFound;
    }

    private static bool ValidPrice(decimal price) => price is > 0 and <= 99_999_999.99m && decimal.Round(price, 2) == price;

    public async Task<IReadOnlyDictionary<string, SubscriptionPlanDto>> PlansAsync(CancellationToken token = default)
    {
        var settings = await PricesAsync(token);

        return new Dictionary<string, SubscriptionPlanDto>
        {
            ["trial"] = new("trial", "Free month", "New partners", "mint", 1, 0, "month", "Try Gather once, with nothing to pay."),
            ["monthly"] = new("monthly", "Monthly", "Flexible", "lil", 1, settings.PartnerMonthly, "month",
                "Pay one month at a time. Nothing renews by itself."),
            ["yearly"] = new("yearly", "Yearly", "Best value", "but", 12, settings.PartnerYearly, "year",
                "Twelve months with one payment.")
        };
    }

    public Task<int?> FirstPartnerAsync(int userId, CancellationToken token) =>
        db.Partners.Where(row => row.OwnerId == userId).OrderBy(row => row.Id).Select(row => (int?)row.Id).FirstOrDefaultAsync(token);

    public async Task<PartnerSubscriptionsDto?> MineAsync(int partnerId, int userId, CancellationToken token = default)
    {
        var partner = await db.Partners.Where(row => row.Id == partnerId && row.OwnerId == userId)
            .Select(row => new { row.Name, row.Status, Approval = row.Application.Status }).SingleOrDefaultAsync(token);
        if (partner is null) return null;

        var today = PartnerVisibility.AmmanToday();
        var rows = await NewestFirst().Where(row => row.PartnerId == partnerId).ToListAsync(token);
        var history = rows.Select(row => ToRow(row, today)).ToArray();
        var current = history.FirstOrDefault(row => row.Shown == "active");
        var pending = history.FirstOrDefault(row => row.Status == "pending");
        var last = history.FirstOrDefault();
        var end = history.Where(row => row.Status == "active").Max(row => row.EndsOn);
        var status = current is not null ? "active"
            : pending is not null ? "pending"
            : last?.Status == "rejected" ? "rejected"
            : end < today ? "expired" : "none";
        var daysLeft = current is not null && end is { } endDate ? endDate.DayNumber - today.DayNumber + 1 : 0;
        var canTry = partner.Status == "active" && partner.Approval == "approved" &&
            pending is null && current is null && !history.Any(row => row.Plan == "trial" && row.Status != "rejected");
        return new(partner.Name, partner.Status, new(status, current, pending, last, end, daysLeft, canTry, history),
            await PlansAsync(token));
    }

    public async Task<RoomResult> RequestAsync(int partnerId, int userId, string? planCode, string? reference,
        CancellationToken token = default)
    {
        var partner = await db.Partners.Where(row => row.Id == partnerId && row.OwnerId == userId)
            .Select(row => new { row.Status, Approval = row.Application.Status }).SingleOrDefaultAsync(token);
        if (partner is null) return RoomResult.NotFound;
        if (partner.Approval != "approved" || partner.Status != "active")
            return RoomResult.Forbidden("Only approved partners with an active account can subscribe.");

        var plans = await PlansAsync(token);
        if (planCode is null || !plans.TryGetValue(planCode, out var plan)) return RoomResult.Invalid("Choose a plan.");

        var rows = db.PartnerSubscriptions.Where(row => row.PartnerId == partnerId);
        if (await rows.AnyAsync(row => row.Status == "pending", token)) return RoomResult.Conflict(PendingMessage);
        if (plan.Id == "trial")
        {
            var today = PartnerVisibility.AmmanToday();
            if (await rows.AnyAsync(row => (row.PlanCode == "trial" && row.Status != "rejected") ||
                (row.Status == "active" && row.StartsOn <= today && row.EndsOn >= today), token))
                return RoomResult.Conflict(TrialMessage);
        }

        reference = reference?.Trim();
        if (plan.Price > 0 && (reference is null || reference.Length is < 4 or > 100))
            return RoomResult.Invalid("Enter a payment reference of 4–100 characters.");

        var request = new PartnerSubscription
        {
            PartnerId = partnerId, PlanCode = plan.Id, Price = plan.Price,
            PaymentReference = plan.Price > 0 ? reference : null, Status = "pending"
        };
        db.PartnerSubscriptions.Add(request);

        try
        {
            await db.SaveChangesAsync(token);
        }
        catch (DbUpdateException error) when (IsDuplicate(error, "UX_partner_subscriptions_one_pending") ||
                                              IsDuplicate(error, "UX_partner_subscriptions_one_trial"))
        {
            db.Entry(request).State = EntityState.Detached;
            return RoomResult.Conflict(IsDuplicate(error, "UX_partner_subscriptions_one_pending") ? PendingMessage : TrialMessage);
        }

        return RoomResult.Ok;
    }

    public async Task<IReadOnlyList<AdminSubscriptionDto>> ListAsync(CancellationToken token)
    {
        var today = PartnerVisibility.AmmanToday();
        var rows = await NewestFirst().Select(row => new { Subscription = row, row.Partner.Name, row.Partner.PartnerType })
            .ToListAsync(token);

        return rows.Select(entry =>
        {
            var row = ToRow(entry.Subscription, today);
            return new AdminSubscriptionDto(row.Id, entry.Subscription.PartnerId, entry.Name, entry.PartnerType,
                row.Plan, row.Price, row.Reference, row.Shown, row.RequestedOn, row.StartsOn, row.EndsOn, row.Reason);
        }).ToArray();
    }

    public async Task<RoomResult> RejectAsync(int subscriptionId, int adminId, string? reason, CancellationToken token)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, adminId, token)) return RoomResult.Forbidden("Administrator access is required.");
        reason = reason?.Trim();
        if (reason is null || reason.Length is < 3 or > 300)
            return RoomResult.Invalid("Enter a reason of 3–300 characters.");

        var target = db.PartnerSubscriptions.Where(row => row.Id == subscriptionId);
        var partner = await target.Select(row => new { row.PartnerId, row.Partner.OwnerId }).SingleOrDefaultAsync(token);
        if (partner is null) return RoomResult.NotFound;

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var now = DateTime.UtcNow;
        var changed = await target.Where(row => row.Status == "pending").ExecuteUpdateAsync(update => update
            .SetProperty(row => row.Status, "rejected").SetProperty(row => row.Reason, reason)
            .SetProperty(row => row.ReviewedBy, adminId).SetProperty(row => row.ReviewedAt, now), token);
        if (changed == 0) return RoomResult.Conflict("This request was already handled.");

        db.Notifications.Add(new Notification
        {
            PartnerId = partner.PartnerId, UserId = partner.OwnerId, ActorId = adminId,
            Kind = "partner_notice", Title = "Your subscription request was not accepted", Detail = reason
        });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> ActivateAsync(int subscriptionId, int adminId, CancellationToken token)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, adminId, token)) return RoomResult.Forbidden("Administrator access is required.");
        var target = db.PartnerSubscriptions.Where(row => row.Id == subscriptionId);
        var request = await target.Select(row => new { row.PartnerId, row.PlanCode, row.Status, row.Partner.OwnerId })
            .SingleOrDefaultAsync(token);
        if (request is null) return RoomResult.NotFound;
        if (request.Status != "pending") return RoomResult.Conflict("This request was already handled.");

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var today = PartnerVisibility.AmmanToday();
        var currentEnd = await db.PartnerSubscriptions
            .Where(row => row.PartnerId == request.PartnerId && row.Status == "active")
            .MaxAsync(row => row.EndsOn, token);
        var start = SubscriptionDates.StartFor(today, currentEnd);
        var end = SubscriptionDates.LastDay(start, request.PlanCode == "yearly" ? 12 : 1);
        var now = DateTime.UtcNow;

        // A partner may have been suspended since submitting the request.
        var eligible = target.Where(row => row.Status == "pending" &&
            row.Partner.Status == "active" && row.Partner.Application.Status == "approved");
        var changed = await eligible.ExecuteUpdateAsync(update => update
            .SetProperty(row => row.Status, "active")
            .SetProperty(row => row.StartsOn, start)
            .SetProperty(row => row.EndsOn, end)
            .SetProperty(row => row.ReviewedBy, adminId)
            .SetProperty(row => row.ReviewedAt, now), token);
        if (changed == 0)
        {
            bool pending = await target.AnyAsync(row => row.Status == "pending", token);
            return RoomResult.Conflict(pending ? "The partner is no longer eligible." : "This request was already handled.");
        }

        db.Notifications.Add(new Notification
        {
            PartnerId = request.PartnerId, UserId = request.OwnerId, ActorId = adminId, Kind = "partner_notice",
            Title = FormattableString.Invariant($"Your subscription is active from {start:d MMM yyyy} to {end:d MMM yyyy}.")
        });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }

    private IOrderedQueryable<PartnerSubscription> NewestFirst() =>
        db.PartnerSubscriptions.AsNoTracking().OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id);

    private static SubscriptionRowDto ToRow(PartnerSubscription row, DateOnly today)
    {
        var shown = row.Status != "active" ? row.Status
            : row.StartsOn > today ? "scheduled"
            : row.EndsOn < today ? "expired" : "active";
        var requested = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc), Amman);
        return new(row.Id, row.PlanCode, row.Price, row.PaymentReference, row.Status, DateOnly.FromDateTime(requested),
            row.StartsOn, row.EndsOn, row.Reason, shown);
    }

    private static bool IsDuplicate(DbUpdateException error, string index) =>
        error.InnerException is SqlException { Number: 2601 } sql && sql.Message.Contains(index, StringComparison.Ordinal);
}