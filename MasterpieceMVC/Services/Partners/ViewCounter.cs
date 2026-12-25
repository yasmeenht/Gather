using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services.Partners;

/// <summary>
/// Counts who opened a partner's page, once per visitor and day. The database only gets the number:
/// who the visitor was stays in memory until midnight and is never saved.
/// </summary>
public sealed class ViewCounter(GatherDbContext db, IMemoryCache seen)
{
    /// <summary>visitor: the user id, or something that stays the same during a visit. fromPlan: opened from a group's options.</summary>
    public async Task CountAsync(int partnerId, int? userId, string visitor, bool fromPlan, CancellationToken token)
    {
        var today = PartnerVisibility.AmmanToday();
        if (userId is int user && (await db.Partners.AnyAsync(row => row.Id == partnerId && row.OwnerId == user, token) ||
            await AccountRoles.IsAdministratorAsync(db, user, token))) return;

        var views = FirstToday("view") ? 1 : 0;
        var opens = fromPlan && FirstToday("open") ? 1 : 0;
        if (views + opens == 0) return;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var changed = await db.PartnerDailyStats.Where(row => row.PartnerId == partnerId && row.StatDate == today).ExecuteUpdateAsync(set => set
                .SetProperty(row => row.ProfileViews, row => row.ProfileViews + views)
                .SetProperty(row => row.ListingOpens, row => row.ListingOpens + opens), token);
            if (changed == 1) return;
            // The first visitor of the day adds the row. When two arrive together, the second finds it and updates it.
            try
            {
                await db.Database.ExecuteSqlAsync($"""
                INSERT INTO partner_daily_stats (partner_id, stat_date, profile_views, listing_opens)
                SELECT {partnerId}, {today}, 0, 0 WHERE NOT EXISTS
                    (SELECT 1 FROM partner_daily_stats WHERE partner_id = {partnerId} AND stat_date = {today})
                """, token);
            }
            catch (System.Data.Common.DbException) { /* the other visitor added it in between */ }
        }

        bool FirstToday(string kind)
        {
            var key = ("partner-view", kind, partnerId, userId?.ToString() ?? visitor, today);
            if (seen.TryGetValue(key, out _)) return false;
            seen.Set(key, true, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24), Size = 1 });
            return true;
        }
    }
}
