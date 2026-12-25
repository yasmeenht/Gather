using System.Linq.Expressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Matching;

/// <summary>The conditions of an offer on the whole bill.</summary>
public sealed record BillOffer(int Id, int PartnerId, string Title, byte Percent, DateOnly Starts, DateOnly Ends, short? MinGroup, byte Days, TimeOnly? From, TimeOnly? To)
{
    public bool AppliesTo(DateOnly date, TimeOnly time, int people) =>
        date >= Starts && date <= Ends && people >= (MinGroup ?? 1) &&
        (From is { } from && To is { } to ? Weekdays.Covers(Days, from, to, date.ToDateTime(time)) : Weekdays.Has(Days, date.DayOfWeek));
}

/// <summary>
/// What one person pays on average: the visible dishes that are not sold out, less the best offer that applies, plus a fee everyone pays.
/// Offers are never added together, and an offer does not lower the fee.
/// </summary>
public sealed record RestaurantPrice(decimal Dishes, decimal Fee, BillOffer? Offer)
{
    public decimal Regular => Dishes + Fee;
    public decimal PerPerson => Less(Offer?.Percent ?? 0);
    public decimal Less(byte percent) => Dishes * (100 - percent) / 100 + Fee;

    public static RestaurantPrice At(decimal dishes, decimal fee, IEnumerable<BillOffer> offers, DateOnly date, TimeOnly time, int people) =>
        new(dishes, fee, offers.Where(row => row.AppliesTo(date, time, people)).OrderByDescending(row => row.Percent).ThenBy(row => row.Id).FirstOrDefault());

    /// <summary>
    /// Offers that may change a group's price: whole bill, visible, not ended, and with checked conditions.
    /// Older offers wrote their conditions only in the description, so they count after the restaurant has saved them again.
    /// </summary>
    public static readonly Expression<Func<GroupOffer, bool>> Counts = row =>
        row.MenuItemId == null && row.TermsChecked && row.EndedAt == null && row.Listing.Moderation == "visible";

    public static readonly Expression<Func<GroupOffer, BillOffer>> Terms = row =>
        new BillOffer(row.ListingId, row.PartnerId, row.Title, row.PercentOff, row.StartsOn, row.EndsOn, row.MinGroup, row.Days, row.FromTime, row.ToTime);

    /// <summary>The price for a group at one time. Null when the restaurant has no dish with a price.</summary>
    public static async Task<RestaurantPrice?> CurrentAsync(GatherDbContext db, int partnerId, DateOnly date, TimeOnly time, int people, CancellationToken token)
    {
        var row = await db.Partners.Where(partner => partner.Id == partnerId && partner.PartnerType == "restaurant")
            .Select(partner => new
            {
                Fee = partner.MandatoryFeePerPerson,
                Dishes = partner.MenuItems.Where(dish => dish.Listing.Moderation == "visible" && !dish.IsSoldOut).Average(dish => (decimal?)dish.Price)
            }).SingleOrDefaultAsync(token);
        if (row?.Dishes is not { } dishes) return null;
        var offers = await db.GroupOffers.Where(offer => offer.PartnerId == partnerId && offer.StartsOn <= date && offer.EndsOn >= date)
            .Where(Counts).Select(Terms).ToListAsync(token);
        return At(dishes, row.Fee, offers, date, time, people);
    }
}
