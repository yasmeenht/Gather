using System.Globalization;
using MasterpieceMVC.Data;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Matching;

internal static class CataloguePrice
{
    // The old importer stored 0 for both free and unparseable prices. Require explicit evidence.
    public static bool IsExplicitlyFree(string? label) =>
        label?.Trim().TrimEnd('.') is { } text &&
        (text.Equals("free", StringComparison.OrdinalIgnoreCase) ||
         text.Equals("free entry", StringComparison.OrdinalIgnoreCase) ||
         text.Equals("free admission", StringComparison.OrdinalIgnoreCase) ||
         text.Equals("0 JD", StringComparison.OrdinalIgnoreCase));

    /// <summary>The entry fee of a place per person. Null when Gather does not know it.</summary>
    public static decimal? Entry(decimal? priceFrom, string? label, decimal mandatoryFee) =>
        priceFrom is null || priceFrom == 0 && !IsExplicitlyFree(label) ? null : priceFrom + mandatoryFee;

    // Current sticker estimate with known mandatory fees. This never updates a saved recommendation.
    internal static async Task<decimal?> CurrentAsync(GatherDbContext db, int? partnerId, int? placeId, int? sessionId,
        CancellationToken token)
    {
        if (sessionId is int session)
            return await db.ActivitySessions.Where(s => s.Id == session && s.Activity.Listing.PartnerId == partnerId)
                .Select(s => (decimal?)(s.Activity.Price + s.Activity.Listing.Partner.MandatoryFeePerPerson))
                .SingleOrDefaultAsync(token);

        if (placeId is int place)
        {
            var row = await db.Places.Where(p => p.Id == place && p.Status == "live")
                .Select(p => new { p.PriceFrom, p.PriceLabel, p.MandatoryFeePerPerson }).SingleOrDefaultAsync(token);
            return row is null ? null : Entry(row.PriceFrom, row.PriceLabel, row.MandatoryFeePerPerson);
        }
        if (partnerId is not int partner) return null;
        return await db.Partners.Where(p => p.Id == partner && p.PartnerType == "restaurant")
            .Select(p => p.MenuItems.Where(m => m.Listing.Moderation == "visible" && !m.IsSoldOut)
                .Average(m => (decimal?)m.Price) + p.MandatoryFeePerPerson)
            .SingleOrDefaultAsync(token);
    }

    public static string PerPerson(decimal? value, string prefix = "") => value switch
    {
        null => "Price unavailable",
        0 => "Free entry",
        _ => prefix + value.Value.ToString("0.##", CultureInfo.InvariantCulture) + " JD per person"
    };
}
