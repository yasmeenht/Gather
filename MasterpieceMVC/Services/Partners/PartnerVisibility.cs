using System.Linq.Expressions;
using MasterpieceMVC.Models.Entities;

namespace MasterpieceMVC.Services.Partners;

/// <summary>
/// The one rule for "members may see this partner". Use it everywhere a partner is shown.
/// Paying makes a partner visible; it never changes their score.
/// </summary>
public static class PartnerVisibility
{
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");

    public static DateTime AmmanNow() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Amman);

    /// <summary>Today's date in Amman (subscriptions start and end on Amman dates).</summary>
    public static DateOnly AmmanToday() => DateOnly.FromDateTime(AmmanNow());

    /// <summary>
    /// Approved application, active and published partner, and an active subscription covering today.
    /// An expression, so EF Core turns it into SQL: <c>db.Partners.Where(PartnerVisibility.IsVisible(today))</c>.
    /// </summary>
    public static Expression<Func<Partner, bool>> IsVisible(DateOnly today) => partner =>
        partner.Application.Status == "approved" &&
        partner.Status == "active" &&
        partner.IsPublished &&
        partner.PartnerSubscriptions.Any(subscription =>
            subscription.Status == "active" &&
            subscription.StartsOn <= today &&
            subscription.EndsOn >= today);
}
