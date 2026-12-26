using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Tours;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data.Seeding;

/// <summary>Restaurants, activities and tours of the example year.</summary>
internal sealed partial class DemoHistoryWriter
{
    /// <summary>These four are the ones in docs/test-accounts.md, so they are the busiest.</summary>
    private static readonly Dictionary<string, int> Busy = new() { ["restaurant-0"] = 170, ["provider-pottery"] = 150, ["guide1"] = 105 };
    private const int SeatsInUse = 36, Ahead = 28;
    private static readonly TimeOnly[] Meals = [new(13, 0), new(14, 0), new(18, 30), new(19, 0), new(19, 30), new(20, 0), new(20, 30)];

    private readonly Dictionary<int, decimal> dishes = [];
    private readonly Dictionary<int, List<BillOffer>> bills = [];
    private readonly Dictionary<int, List<(DateTime From, DateTime Until, int People)>> seated = [];
    private readonly Dictionary<int, List<ActivitySession>> sessions = [];
    private readonly Dictionary<int, List<TourFacts>> tours = [];
    private readonly Dictionary<int, List<TourDeparture>> departures = [];
    private readonly Dictionary<TourDeparture, int> joined = [];
    private readonly HashSet<(int Guide, DateOnly Day)> guided = [];
    private List<int> languages = [];

    private async Task PrepareAsync()
    {
        languages = await db.Tags.Where(row => row.Kind == "language" && (row.Name == "Arabic" || row.Name == "English")).Select(row => row.Id).ToListAsync();
        var admin = await db.UserRoles.Where(row => db.Roles.Any(role => role.Id == row.RoleId && role.Name == Models.AppRoles.Admin)).MinAsync(row => row.UserId);
        foreach (var partner in partners)
        {
            // The year that ends where the present subscription starts.
            var first = await db.PartnerSubscriptions.Where(row => row.PartnerId == partner.Id && row.Status == "active").OrderBy(row => row.StartsOn).FirstOrDefaultAsync();
            if (first?.StartsOn is { } begins && LocalDay(partner.CreatedAt).AddDays(5) < begins)
                db.PartnerSubscriptions.Add(new PartnerSubscription
                {
                    PartnerId = partner.Id, PlanCode = "yearly", Price = first.Price, PaymentReference = "DEMO-FIRST-YEAR", Status = "active", StartsOn = begins.AddYears(-1), EndsOn = begins.AddDays(-1),
                    CreatedAt = partner.CreatedAt.AddDays(1), ReviewedAt = partner.CreatedAt.AddDays(1), ReviewedBy = admin
                });
        }
        await MenusAsync();
        await SessionsAsync();
        await ToursAsync();
        await db.SaveChangesAsync();
        foreach (var offer in db.GroupOffers.Local) bills[offer.PartnerId].Add(new(offer.ListingId, offer.PartnerId, offer.Title, offer.PercentOff, offer.StartsOn, offer.EndsOn, offer.MinGroup, offer.Days, offer.FromTime, offer.ToTime));
    }

    private async Task MenusAsync()
    {
        foreach (var partner in partners.Where(row => row.PartnerType == "restaurant"))
        {
            (bills[partner.Id], seated[partner.Id]) = ([], []);
            dishes[partner.Id] = await db.MenuItems.Where(row => row.PartnerId == partner.Id && row.Listing.Moderation == "visible" && !row.IsSoldOut).AverageAsync(row => row.Price);
            void Offer(string title, string text, int percent, DateOnly from, DateOnly to, short? people, byte days = 127, TimeOnly? opens = null, TimeOnly? closes = null)
            {
                var listing = new Listing { PartnerId = partner.Id, Kind = "offer", CreatedAt = Utc(from.AddDays(-4), new(10, 0)) };
                listing.GroupOffer = new GroupOffer { PartnerId = partner.Id, Title = title, Description = text, PercentOff = (byte)percent, StartsOn = from, EndsOn = to, MinGroup = people, Days = days, FromTime = opens, ToTime = closes, TermsChecked = true };
                db.Listings.Add(listing);
            }
            var percent = 10 + partner.Id % 3 * 5;
            Offer("Spring tables", "For groups of four or more, on the whole bill.", percent, today.AddDays(-300), today.AddDays(-215), 4);
            Offer("Summer evenings", "Late dinners cost less from Sunday to Wednesday.", 15, today.AddDays(-200), today.AddDays(-110), null, 0b0001111, new(18, 0), new(23, 0));
            Offer("Lunch together", "For groups that come before four in the afternoon.", 20, today.AddDays(-95), today.AddDays(35), 4, 127, new(12, 0), new(16, 0));
            Offer("Big winter table", "Six people or more, every evening.", percent, today.AddDays(-30), today.AddDays(60), 6, 127, new(18, 0), new(23, 0));
            if (partner.TotalSeats >= 50) db.PartnerSeatWindows.Add(new PartnerSeatWindow { PartnerId = partner.Id, Days = 0b0110000, FromTime = new(18, 0), ToTime = new(23, 0), Seats = 50 });
        }
    }

    /// <summary>Sessions every week of the year and for the next four weeks. A few were cancelled before anyone booked, some seats came by phone.</summary>
    private async Task SessionsAsync()
    {
        var all = await db.Activities.Include(row => row.Listing).ToListAsync();
        var existing = (await db.ActivitySessions.AsNoTracking().Select(row => new { row.ActivityId, row.SessionDate, row.StartTime }).ToListAsync()).Select(row => (row.ActivityId, row.SessionDate, row.StartTime)).ToHashSet();
        foreach (var partner in partners.Where(row => row.PartnerType == "activity"))
        {
            var mine = sessions[partner.Id] = [];
            var busy = Busy.ContainsKey(partner.Owner.Email!.Split('@')[0]);
            (DayOfWeek Day, TimeOnly Time)[] week = busy ? [(DayOfWeek.Tuesday, new(18, 0)), (DayOfWeek.Thursday, new(18, 30)), (DayOfWeek.Friday, new(16, 0)), (DayOfWeek.Saturday, new(11, 0))]
                : [(DayOfWeek.Friday, new(16, 0)), (DayOfWeek.Saturday, new(17, 0))];
            foreach (var activity in all.Where(row => row.Listing.PartnerId == partner.Id))
                for (var day = LocalDay(start); day <= today.AddDays(Ahead); day = day.AddDays(1))
                    foreach (var (_, time) in week.Where(row => row.Day == day.DayOfWeek && !existing.Contains((activity.ListingId, day, row.Time))))
                    {
                        if (Chance(.04)) continue;
                        var session = new ActivitySession { Activity = activity, SessionDate = day, StartTime = time, Capacity = (short)(busy ? 12 : 14) };
                        var begins = Utc(day, time);
                        db.ActivitySessions.Add(session);
                        if (Chance(.02) && begins.AddDays(-2) < now)
                        {
                            (session.Status, session.CancelledAt, session.CancelReason) = ("cancelled", begins.AddDays(-2), Pick(DemoWords.Cancelled));
                            continue;
                        }
                        mine.Add(session);
                        for (var phone = Chance(.55) ? random.Next(1, 4) : 0; phone > 0; phone--)
                        {
                            var booked = Between(begins.AddDays(-8), begins.AddHours(-3));
                            var seats = (short)random.Next(1, 5);
                            if (booked >= now || session.SeatsBooked + seats > session.Capacity - 4) continue;
                            session.SessionBookings.Add(new SessionBooking { GuestName = Pick(DemoWords.WalkIns), Seats = seats, CreatedAt = booked });
                            session.SeatsBooked += seats;
                        }
                    }
        }
    }

    private async Task ToursAsync()
    {
        var facts = await TourFacts.LoadAsync(TourFacts.Offered(db, today), default);
        foreach (var guide in partners.Where(row => row.PartnerType == "guide"))
        {
            tours[guide.Id] = facts.Where(row => row.GuideId == guide.Id && row.Price is not null).ToList();
            if (!await db.PartnerHours.AnyAsync(row => row.PartnerId == guide.Id))
                db.PartnerHours.AddRange(Enumerable.Range(0, 7).Select(day => new PartnerHour { PartnerId = guide.Id, Weekday = (byte)day, IsClosed = false, OpensAt = new(8, 0), ClosesAt = new(20, 0) }));
            foreach (var tour in tours[guide.Id].Where(row => row.FixedDates))
            {
                var dates = departures[tour.Id] = await db.TourDepartures.Where(row => row.TourId == tour.Id && row.Status == "open" && row.StartsOn > today).ToListAsync();
                for (var day = today.AddDays(-7 - ((int)today.DayOfWeek + 1) % 7); day > LocalDay(start); day = day.AddDays(-7))
                {
                    var date = new TourDeparture { TourId = tour.Id, StartsOn = day, StartTime = new(9, 0), Seats = (short)tour.MaxGroup, OtherSeats = (short)random.Next(0, 5) };
                    db.TourDepartures.Add(date);
                    dates.Add(date);
                }
                foreach (var date in dates) { joined[date] = date.OtherSeats; guided.Add((guide.Id, date.StartsOn)); }
            }
        }
    }

    // ---------- one business and its year ----------

    private void Visits(Partner partner)
    {
        var count = Busy.GetValueOrDefault(partner.Owner.Email!.Split('@')[0], partner.PartnerType == "guide" ? random.Next(60, 75) : random.Next(28, 58));
        for (var index = 0; index < count; index++) Visit(partner, Moment(), null);
        // Something to do today: fresh requests, and confirmed groups in the next two weeks.
        var known = Busy.ContainsKey(partner.Owner.Email.Split('@')[0]);
        for (var index = known ? 3 : 1; index > 0; index--) Visit(partner, now.AddMinutes(-random.Next(40, 1500)), Ending.Wait);
        for (var index = known ? 4 : 1; index > 0; index--) Visit(partner, now.AddHours(-random.Next(50, 330)), Ending.Confirm);
    }

    private void Visit(Partner partner, DateTime sent, Ending? wanted)
    {
        sent = Awake(sent);
        var type = partner.PartnerType switch { "restaurant" => "restaurant", "activity" => "activity", _ => "tourism" };
        var size = Pick(new[] { 2, 3, 3, 4, 4, 4, 5, 5, 6, 6, 7, 8, 9 });
        if (Find(partner, sent, size, null) is not { } winner) return;
        var visit = Utc(winner.Day, winner.Time);
        var group = Group(Math.Min(size, random.Next(2, 7)), sent, winner.Day);
        if (group.Count < 2) return;

        // Two more places of the same kind, near the same day.
        var others = partners.Where(row => row.PartnerType == partner.PartnerType && row.Id != partner.Id).OrderBy(row => row.CityId == partner.CityId ? 0 : 1).ThenBy(_ => random.Next()).ToList();
        var offers = new List<Offer> { winner };
        foreach (var other in others)
            if (offers.Count < 3 && Find(other, sent, size, winner.Day) is { } offer) offers.Add(offer);
        var place = random.NextDouble() switch { < .6 => 0, < .87 => 1, _ => 2 };
        offers.RemoveAt(0);
        offers.Insert(Math.Min(place, offers.Count), winner);
        var budget = Math.Ceiling(offers.Max(row => row.Price) / 5) * 5 + 5 * random.Next(0, 3);

        // Not every plan becomes a request.
        if (wanted is null && Chance(.12))
        {
            Plan(type, group, sent, offers, winner, size, budget, Pick(new[] { "final", "vote", "recs" }));
            return;
        }
        var ending = wanted ?? Draw(visit);
        if (ending is Ending.Confirm or Ending.Cancel && !Fits(winner, size)) ending = Ending.Decline;
        var room = Plan(type, group, sent, offers, winner, size, budget);
        var request = new PartnerRequest
        {
            Room = room, PartnerId = partner.Id, RequestedBy = group[0].Id, RequestedDate = winner.Day, RequestedTime = winner.Time, GroupSize = (short)size, TotalBudget = budget * size,
            Note = Chance(.5) ? Pick(DemoWords.Notes) : null, Session = winner.Session, TourId = winner.Tour?.Id, Departure = winner.Departure, LanguageId = winner.Tour is null || languages.Count == 0 ? null : Pick(languages),
            VisitMinutes = partner.PartnerType == "activity" ? null : (short)winner.Minutes, UnitPrice = partner.PartnerType == "activity" ? null : Math.Round(winner.Price, 2),
            DiscountTitle = winner.Discount?.Title, DiscountPercent = winner.Discount?.Percent, CreatedAt = sent, UpdatedAt = sent
        };
        room.PartnerRequests.Add(request);
        Settle(request, partner, visit, ending);
        if (request.Events.FirstOrDefault(step => step.ToStatus == RequestStatus.Confirmed) is not { } yes) return;

        var kept = request.Status == RequestStatus.Confirmed;
        if (winner.Session is { } session)
        {
            session.SessionBookings.Add(new SessionBooking { Request = request, Seats = (short)size, CreatedAt = yes.CreatedAt, ReleasedAt = kept ? null : request.UpdatedAt });
            if (kept) session.SeatsBooked += (short)size;
        }
        if (!kept) return;
        if (partner.PartnerType == "restaurant") seated[partner.Id].Add((visit, visit.AddMinutes(winner.Minutes), size));
        if (winner.Departure is { } date) joined[date] += size;
        else if (winner.Tour is not null) guided.Add((partner.Id, winner.Day));
        Complete(room, visit);
    }

    private bool Fits(Offer offer, int size)
    {
        var at = Utc(offer.Day, offer.Time);
        if (offer.Session is { } session) return session.SeatsBooked + size <= session.Capacity;
        if (offer.Departure is { } date) return joined[date] + size <= date.Seats;
        if (offer.Tour is not null) return !guided.Contains((offer.Partner.Id, offer.Day));
        return seated[offer.Partner.Id].Where(row => row.From < at.AddMinutes(offer.Minutes) && at < row.Until).Sum(row => row.People) + size <= SeatsInUse;
    }

    /// <summary>A time this business can offer after the request, near the given day when there is one. Null when nothing fits.</summary>
    private Offer? Find(Partner partner, DateTime sent, int size, DateOnly? near)
    {
        var (from, until) = near is { } day ? (day.AddDays(-3), day.AddDays(3)) : (LocalDay(sent).AddDays(2), LocalDay(sent).AddDays(19));
        if (from <= LocalDay(sent).AddDays(1)) from = LocalDay(sent).AddDays(2);
        var days = Enumerable.Range(0, Math.Max(0, until.DayNumber - from.DayNumber + 1)).Select(from.AddDays).ToList();
        if (days.Count == 0) return null;

        if (partner.PartnerType == "activity")
        {
            var open = sessions[partner.Id].Where(row => row.SessionDate >= from && row.SessionDate <= until && row.SeatsBooked + size <= row.Capacity).ToList();
            return open.Count == 0 ? null : Pick(open) is var session ? new(partner, session.Activity.Name, session.SessionDate, session.StartTime, session.Activity.Price, session.Activity.DurationMinutes, Session: session) : null;
        }
        if (partner.PartnerType == "guide")
        {
            var fits = tours[partner.Id].Where(row => size >= row.MinGroup && size <= row.MaxGroup).ToList();
            foreach (var tour in fits.OrderBy(_ => random.Next()))
            {
                if (tour.FixedDates)
                {
                    if (departures[tour.Id].Where(row => row.StartsOn >= from && row.StartsOn <= until && joined[row] + size <= row.Seats).OrderBy(_ => random.Next()).FirstOrDefault() is { } date)
                        return new(partner, tour.Name, date.StartsOn, date.StartTime, tour.Price!.PerPerson(size), tour.Minutes, Tour: tour, Departure: date);
                    continue;
                }
                var time = Pick(new TimeOnly[] { new(9, 0), new(10, 0) });
                var free = days.Where(row => !guided.Contains((partner.Id, row)) && tour.OpenDuring(row, time)).ToList();
                if (free.Count > 0) return new(partner, tour.Name, Weekend(free), time, tour.Price!.PerPerson(size), tour.Minutes, Tour: tour);
            }
            return null;
        }

        for (var attempt = 0; attempt < 6; attempt++)
        {
            var (date, time) = (Weekend(days), Pick(Meals));
            var price = RestaurantPrice.At(dishes[partner.Id], partner.MandatoryFeePerPerson, bills[partner.Id], date, time, size);
            var offer = new Offer(partner, partner.Name, date, time, Math.Round(price.PerPerson, 2), partner.VisitMinutes, Discount: price.Offer);
            if (Fits(offer, size)) return offer;
        }
        return null;
    }

    /// <summary>Groups meet from Thursday to Saturday more than twice as often as on other days.</summary>
    private DateOnly Weekend(List<DateOnly> days)
    {
        var day = Pick(days);
        return day.DayOfWeek is DayOfWeek.Thursday or DayOfWeek.Friday or DayOfWeek.Saturday || Chance(.4) ? day : Pick(days);
    }
}
