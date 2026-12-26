using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Requests;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

/// <summary>
/// Reads the rows behind the Insights page. A partner sees numbers about their own requests and page only: never a vote, a wish,
/// a member's budget, another partner, or what one single group chose.
/// </summary>
public sealed class InsightsService(GatherDbContext db)
{
    public async Task<InsightsViewModel> BuildAsync(Partner partner, string? periodKey, CancellationToken token)
    {
        var today = PartnerVisibility.AmmanToday();
        var period = InsightMath.Period(periodKey, today);
        var events = partner.PartnerType == "events";
        var all = await RequestsAsync(partner.Id, period, token);
        var requests = all.Where(row => Day(row) >= period.From).ToList();
        var blocks = partner.PartnerType switch
        {
            "restaurant" => await RestaurantAsync(partner.Id, period, requests, token),
            "activity" => await ActivitiesAsync(partner.Id, period, requests, token),
            "guide" => await ToursAsync(partner.Id, period, requests, token),
            _ => await ItemsAsync(requests, token)
        };
        var path = events ? EventPath(requests) : await PathAsync(partner.Id, period, token);
        var views = await ViewsAsync(partner.Id, period, token);
        var figures = Figures(partner, period, all, requests);
        if (events) figures.AddRange(await ProposalsAsync(requests, token));

        return new InsightsViewModel
        {
            Type = PartnerTypeCatalog.Find(partner.PartnerType)!, Period = period, Requests = requests.Count, Groups = requests.Select(row => row.RoomId).Distinct().Count(), Figures = figures,
            Trend = InsightMath.Buckets(period, (from, to) =>
            {
                var those = requests.Where(row => Day(row) >= from && Day(row) <= to).ToList();
                return (those.Count, those.Count(row => row.WasConfirmed));
            }),
            Outcomes = InsightMath.Outcomes(requests, events), Path = path, Times = InsightMath.Times(requests), Views = views, Blocks = blocks,
            Tips = await TipsAsync(partner, requests, path, views, blocks, token)
        };
    }

    private static DateOnly Day(InsightRequest request) => DateOnly.FromDateTime(PartnerVisibility.ToAmman(request.CreatedAt));

    /// <summary>The requests of this time and of the time before it, with their history.</summary>
    private async Task<List<InsightRequest>> RequestsAsync(int partnerId, InsightPeriod period, CancellationToken token)
    {
        var since = PartnerVisibility.DayStartUtc(period.PreviousFrom);
        var rows = db.PartnerRequests.AsNoTracking().Where(row => row.PartnerId == partnerId && row.CreatedAt >= since);
        var steps = (await rows.SelectMany(row => row.Events).Select(row => new { row.RequestId, row.Kind, row.ToStatus, row.Side, row.CreatedAt }).ToListAsync(token))
            .ToLookup(row => row.RequestId, row => new InsightStep(row.Kind, row.ToStatus, row.Side, row.CreatedAt));
        return (await rows.Select(row => new { row.Id, row.RoomId, row.Status, row.RequestedDate, row.RequestedTime, row.GroupSize, row.CreatedAt }).ToListAsync(token))
            .Select(row => new InsightRequest(row.Id, row.RoomId, row.Status, row.RequestedDate, row.RequestedTime, row.GroupSize, row.CreatedAt, [.. steps[row.Id]])).ToList();
    }

    private static List<InsightFigure> Figures(Partner partner, InsightPeriod period, List<InsightRequest> all, List<InsightRequest> requests)
    {
        var earlier = all.Count - requests.Count;
        var knewBefore = DateOnly.FromDateTime(PartnerVisibility.ToAmman(partner.CreatedAt)) <= period.PreviousFrom;
        var figures = new List<InsightFigure>();
        // The title already says how many asked, so the number comes back only with a comparison.
        if (InsightMath.Change(requests.Count, earlier, knewBefore) is { } change) figures.Add(new(requests.Count.ToString(), requests.Count == 1 ? "request" : "requests", null, change));
        var ended = requests.Where(row => row.WasConfirmed || !RequestStatus.IsPending(row.Status)).ToList();
        if (ended.Count > 0)
            figures.Add(new(InsightMath.Share(ended.Count(row => row.WasConfirmed), ended.Count), "confirmed", $"of {InsightMath.Count(ended.Count, "finished request")}"));
        var answers = requests.Select(row => row.AnsweredAfter).OfType<TimeSpan>().ToList();
        if (InsightMath.Median(answers) is { } median)
            figures.Add(new(InsightMath.Duration(median), "until you answer", answers.Count == 1 ? "from one answer" : $"the middle of {answers.Count} answers"));
        if (requests.Count >= 3)
            figures.Add(new(PageText.Number(Math.Round((decimal)requests.Average(row => row.People), 1)), partner.PartnerType == "events" ? "guests at a usual event" : "people in a usual group", $"from {requests.Count} requests"));
        return figures;
    }

    /// <summary>
    /// Groups that saw this partner in their options, chose it, asked and got a yes. Each step counts only groups of the step before.
    /// With few groups the steps stay hidden, because then a partner could tell how one group decided.
    /// </summary>
    private async Task<InsightPath> PathAsync(int partnerId, InsightPeriod period, CancellationToken token)
    {
        var since = PartnerVisibility.DayStartUtc(period.From);
        var seen = (await db.Recommendations.AsNoTracking().Where(row => row.PartnerId == partnerId && row.CreatedAt >= since)
            .Select(row => new { row.RoomId, row.IsFinal }).ToListAsync(token)).GroupBy(row => row.RoomId).ToDictionary(room => room.Key, room => room.Any(row => row.IsFinal));
        const string title = "From suggestion to booking";
        if (seen.Count < InsightMath.Enough)
            return new(title, $"You see each step once {InsightMath.Enough} groups had you in their options. With fewer, the numbers would show how one group decided.", seen.Count, []);

        var chosen = seen.Where(room => room.Value).Select(room => room.Key).ToList();
        var asked = (await db.PartnerRequests.AsNoTracking().Where(row => row.PartnerId == partnerId && chosen.Contains(row.RoomId))
            .Select(row => new { row.RoomId, Yes = row.Status == RequestStatus.Confirmed || row.Events.Any(step => step.ToStatus == RequestStatus.Confirmed) }).ToListAsync(token))
            .GroupBy(row => row.RoomId).Select(room => room.Any(row => row.Yes)).ToList();
        return new(title, "Groups that got their options in this time.", seen.Count,
            Steps(("Had you in their options", seen.Count), ("Chose you", chosen.Count), ("Sent a request", asked.Count), ("Got your yes", asked.Count(yes => yes))));
    }

    private static InsightPath EventPath(List<InsightRequest> requests)
    {
        var yes = requests.Where(row => row.Steps.Any(step => step.Side == "partner" && step.To == RequestStatus.InProgress) || row.WasConfirmed).ToList();
        var opened = yes.Where(row => row.WasConfirmed || row.Steps.Any(step => step.Kind is "opened" or "offer")).ToList();
        return new("From request to event", "Requests sent to you in this time.", requests.Count, requests.Count == 0 ? [] :
            Steps(("Asked you", requests.Count), ("You said yes", yes.Count), ("Opened a studio with you", opened.Count), ("Confirmed the event", opened.Count(row => row.WasConfirmed))));
    }

    private static InsightRow[] Steps(params (string Name, int Count)[] steps) =>
        [.. steps.Select((step, index) => new InsightRow(step.Name, step.Count, index == 0 || steps[index - 1].Count == 0 ? "" : InsightMath.Share(step.Count, steps[index - 1].Count) + (index == 1 ? " of them" : " of those"), steps[0].Count))];

    private async Task<InsightViews> ViewsAsync(int partnerId, InsightPeriod period, CancellationToken token)
    {
        // Counting started on the same day for everyone, so a partner without visits still gets an honest zero.
        var since = await db.PartnerDailyStats.MinAsync(row => (DateOnly?)row.StatDate, token);
        var days = await db.PartnerDailyStats.AsNoTracking().Where(row => row.PartnerId == partnerId && row.StatDate >= period.From && row.StatDate <= period.To).ToListAsync(token);
        return new(since, days.Sum(row => row.ProfileViews), days.Sum(row => row.ListingOpens), InsightMath.Buckets(period, (from, to) =>
        {
            var those = days.Where(row => row.StatDate >= from && row.StatDate <= to).ToList();
            return (those.Sum(row => row.ProfileViews), those.Sum(row => row.ListingOpens));
        }));
    }

    // ---------- what only one kind of business has ----------

    private async Task<IReadOnlyList<InsightBlock>> RestaurantAsync(int partnerId, InsightPeriod period, List<InsightRequest> requests, CancellationToken token)
    {
        var plan = (await SeatPlan.LoadAsync(db, [partnerId], period.From, period.To, token)).GetValueOrDefault(partnerId);
        var fullest = (plan?.Groups ?? []).Where(row => DateOnly.FromDateTime(row.From) >= period.From && row.From <= PartnerVisibility.AmmanNow())
            .Select(row => new { At = row.From, People = plan!.PeopleAt(row.From), Seats = plan.SeatsAt(row.From) })
            .GroupBy(row => DateOnly.FromDateTime(row.At)).Select(day => day.MaxBy(row => row.People)!)
            .OrderByDescending(row => row.People).ThenByDescending(row => row.At).Take(5)
            .Select(row => new InsightRow($"{PageText.ShortDay(DateOnly.FromDateTime(row.At))}, {PartnerText.Clock(TimeOnly.FromDateTime(row.At))}", row.People,
                row.Seats is > 0 ? $"{row.People} of {row.Seats} seats" : InsightMath.Count(row.People, "person", "people"), row.Seats is > 0 ? row.Seats : null)).ToList();

        var ids = requests.Select(row => row.Id).ToList();
        var given = (await db.PartnerRequests.AsNoTracking().Where(row => row.PartnerId == partnerId && row.DiscountTitle != null && ids.Contains(row.Id))
            .Select(row => new { row.Id, row.DiscountTitle }).ToListAsync(token)).ToLookup(row => row.DiscountTitle!, row => row.Id);
        var today = period.To;
        var running = await db.GroupOffers.AsNoTracking().Where(row => row.PartnerId == partnerId && row.MenuItemId == null && row.TermsChecked && row.EndedAt == null &&
            row.StartsOn <= today && row.EndsOn >= today && row.Listing.Moderation == "visible").Select(row => row.Title).ToListAsync(token);
        var offers = given.Select(row => row.Key).Union(running).Select(title =>
        {
            var asked = given[title].ToHashSet();
            var yes = requests.Count(row => asked.Contains(row.Id) && row.WasConfirmed);
            return new InsightRow(title, asked.Count, asked.Count == 0 ? "no request yet" : $"{InsightMath.Count(asked.Count, "request")}, {yes} confirmed");
        }).OrderByDescending(row => row.Value).ToList();

        return
        [
            new("Your fullest moments", "Gather groups at the same time, against the seats you give Gather today. Your other guests are not counted.", "Confirmed groups that have been here appear in this list.", fullest),
            new("Your offers", "Requests that came with the offer in their price.", "You have no offer on the whole bill at the moment.", offers)
        ];
    }

    private async Task<IReadOnlyList<InsightBlock>> ActivitiesAsync(int partnerId, InsightPeriod period, List<InsightRequest> requests, CancellationToken token)
    {
        var sessions = await db.ActivitySessions.AsNoTracking().Where(row => row.Activity.Listing.PartnerId == partnerId && row.Status == "open" &&
                row.SessionDate >= period.From && row.SessionDate <= period.To)
            .Select(row => new { row.ActivityId, row.Activity.Name, Capacity = (int)row.Capacity, Booked = (int)row.SeatsBooked,
                ByHand = row.SessionBookings.Where(booking => booking.RequestId == null && booking.ReleasedAt == null).Sum(booking => (int?)booking.Seats) ?? 0 }).ToListAsync(token);
        var filled = sessions.GroupBy(row => new { row.ActivityId, row.Name }).Select(row => new InsightRow(row.Key.Name, row.Sum(item => item.Booked),
                $"{row.Sum(item => item.Booked)} of {row.Sum(item => item.Capacity)} seats in {InsightMath.Count(row.Count(), "session")}", row.Sum(item => item.Capacity)))
            .OrderByDescending(row => row.Of > 0 ? row.Value / row.Of : 0).ThenBy(row => row.Name).ToList();
        int byHand = sessions.Sum(row => row.ByHand), booked = sessions.Sum(row => row.Booked);
        List<InsightRow> sources = booked == 0 ? [] :
        [
            new("Gather groups", booked - byHand, InsightMath.Count(booked - byHand, "seat"), booked),
            new("Added by you", byHand, InsightMath.Count(byHand, "seat"), booked)
        ];

        var ids = requests.Select(row => row.Id).ToList();
        var asked = (await db.PartnerRequests.AsNoTracking().Where(row => row.PartnerId == partnerId && ids.Contains(row.Id) && row.Session != null)
            .Select(row => row.Session!.Activity.Name).ToListAsync(token)).GroupBy(name => name)
            .Select(row => new InsightRow(row.Key, row.Count(), InsightMath.Count(row.Count(), "request"))).OrderByDescending(row => row.Value).ThenBy(row => row.Name).Take(6).ToList();
        return
        [
            new("How full your sessions were", "Sessions that took place in this time.", "Sessions appear here after their day.", filled),
            new("Where the seats came from", "Booked seats of the same sessions.", "No seat was booked in this time.", sources),
            new("Most asked for", "Requests for each activity.", "No group asked for an activity in this time.", asked)
        ];
    }

    private async Task<IReadOnlyList<InsightBlock>> ToursAsync(int partnerId, InsightPeriod period, List<InsightRequest> requests, CancellationToken token)
    {
        var ids = requests.Select(row => row.Id).ToList();
        var confirmed = requests.Where(row => row.WasConfirmed).Select(row => row.Id).ToHashSet();
        var asked = await db.PartnerRequests.AsNoTracking().Where(row => row.PartnerId == partnerId && ids.Contains(row.Id) && row.TourId != null)
            .Select(row => new { row.Id, TourId = row.TourId!.Value }).ToListAsync(token);
        var tours = await db.TourPackages.AsNoTracking().Where(row => row.PartnerId == partnerId)
            .Select(row => new { row.ListingId, row.Name, row.Status, Places = row.Stops.Select(stop => stop.Place.Name).ToList() }).ToListAsync(token);
        var perTour = tours.Select(tour => new { tour, Requests = asked.Where(row => row.TourId == tour.ListingId).ToList() }).Where(row => row.Requests.Count > 0 || row.tour.Status == "active")
            .Select(row => new InsightRow(row.tour.Name, row.Requests.Count, row.Requests.Count == 0 ? "no request yet"
                : $"{InsightMath.Count(row.Requests.Count, "request")}, {row.Requests.Count(item => confirmed.Contains(item.Id))} confirmed"))
            .OrderByDescending(row => row.Value).ThenBy(row => row.Name).ToList();
        var places = asked.SelectMany(row => tours.Single(tour => tour.ListingId == row.TourId).Places.Distinct()).GroupBy(name => name)
            .Select(row => new InsightRow(row.Key, row.Count(), InsightMath.Count(row.Count(), "request"))).OrderByDescending(row => row.Value).ThenBy(row => row.Name).Take(6).ToList();
        var dates = await db.TourDepartures.AsNoTracking().Where(row => row.Tour.PartnerId == partnerId && row.Status == "open" && row.StartsOn >= period.From && row.StartsOn <= period.To)
            .OrderByDescending(row => row.StartsOn).Take(6)
            .Select(row => new { row.Tour.Name, row.StartsOn, Seats = (int)row.Seats, Other = (int)row.OtherSeats,
                Groups = db.PartnerRequests.Where(request => request.DepartureId == row.Id && request.Status == RequestStatus.Confirmed).Sum(request => (int?)request.GroupSize) ?? 0 }).ToListAsync(token);
        List<InsightBlock> blocks =
        [
            new("Your tours", "Requests for each tour.", "Create a tour, so that groups can find you.", perTour),
            new("Places groups wanted to see", "The stops of the tours they asked for.", "The places appear here after the first request.", places)
        ];
        if (dates.Count > 0)
            blocks.Add(new("Fixed dates", "How full they were.", "", dates.Select(row => new InsightRow($"{PageText.ShortDay(row.StartsOn)}, {row.Name}", row.Groups + row.Other, $"{row.Groups + row.Other} of {row.Seats} seats", row.Seats)).ToList()));
        return blocks;
    }

    /// <summary>What customers take, from the newest version of each studio. Parts the organiser always includes say nothing about demand.</summary>
    private async Task<IReadOnlyList<InsightBlock>> ItemsAsync(List<InsightRequest> requests, CancellationToken token)
    {
        var ids = requests.Select(row => row.Id).ToList();
        var lines = await db.OfferItems.AsNoTracking().Where(row => ids.Contains(row.RequestId) && row.Version == row.Request.OfferVersion &&
                !(row.Kind == "feature" && db.EventFeatures.Any(item => item.Id == row.SourceId && item.AlwaysIncluded)))
            .Select(row => new { row.RequestId, row.Kind, row.SourceId, row.Label }).ToListAsync(token);
        var studios = lines.Select(row => row.RequestId).Distinct().Count();
        var items = lines.GroupBy(row => new { row.Kind, row.SourceId }).Select(row => new InsightRow(row.Last().Label, row.Select(item => item.RequestId).Distinct().Count(),
                $"in {row.Select(item => item.RequestId).Distinct().Count()} of {InsightMath.Count(studios, "studio")}", studios))
            .OrderByDescending(row => row.Value).ThenBy(row => row.Name).Take(8).ToList();
        return [new("What ends up on the table", "Items in the newest version of each studio.", "Items appear here after the first version is sent.", items)];
    }

    private async Task<IReadOnlyList<InsightFigure>> ProposalsAsync(List<InsightRequest> requests, CancellationToken token)
    {
        var ids = requests.Where(row => row.WasConfirmed).Select(row => row.Id).ToList();
        if (ids.Count < 3) return [];
        var agreed = await db.PartnerRequests.AsNoTracking().Where(row => ids.Contains(row.Id) && row.OfferTotal != null && row.OfferVersion != null)
            .Select(row => new { Total = row.OfferTotal!.Value, Version = row.OfferVersion!.Value }).ToListAsync(token);
        if (agreed.Count < 3) return [];
        return
        [
            new(PageText.Money(Math.Round(agreed.Average(row => row.Total))), "usual agreed price", "a quotation, not a payment"),
            new(PageText.Number(Math.Round((decimal)agreed.Average(row => row.Version), 1)), "versions until you agree", $"from {agreed.Count} events")
        ];
    }

    // ---------- what to do next ----------

    /// <summary>At most three ideas, and each one names the number it comes from.</summary>
    private async Task<IReadOnlyList<OverviewTask>> TipsAsync(Partner partner, List<InsightRequest> requests, InsightPath path, InsightViews views,
        IReadOnlyList<InsightBlock> blocks, CancellationToken token)
    {
        var tips = new List<OverviewTask>();
        var missed = requests.Count(row => row.Status == RequestStatus.Expired && row.Steps.All(step => step.Side != "partner"));
        if (missed > 0)
            tips.Add(new("clock", $"{InsightMath.Count(missed, "request")} ended without your answer", "A short no is better than silence. If you are away, pause new requests or block those days.", "/Workspace/Calendar", "Open the calendar"));
        var answers = requests.Select(row => row.AnsweredAfter).OfType<TimeSpan>().ToList();
        if (answers.Count >= 3 && InsightMath.Median(answers) is { TotalHours: > 24 } slow)
            tips.Add(new("mail", $"Groups usually wait {InsightMath.Duration(slow)} for you", "They cannot finish their plan before you answer.", "/Workspace/Requests?view=waiting", "See open requests"));

        if (partner.PartnerType == "restaurant" && partner.GatherSeats is null)
            tips.Add(new("food", "Say how many seats groups can have", "Without that number, Gather cannot stop two groups from taking the same tables.", "/Workspace/Seats", "Set your seats"));
        if (partner.PartnerType == "activity")
        {
            var rows = blocks[0].Rows.Where(row => row.Of >= 10).ToList();
            if (rows.FirstOrDefault(row => row.Value / row.Of >= .8m) is { } full)
                tips.Add(new("run", $"“{full.Name}” is almost always full", $"{full.Text}. Another session could find its people.", "/Workspace/Sessions", "Add a session"));
            else if (rows.LastOrDefault(row => row.Value / row.Of < .25m) is { } empty)
                tips.Add(new("run", $"“{empty.Name}” has many empty seats", $"{empty.Text}. Try another day or time.", "/Workspace/Sessions", "Look at the sessions"));
        }
        if (partner.PartnerType == "events" && blocks[0].Rows.Count > 0)
        {
            var bare = await db.EventFeatures.Where(row => row.PartnerId == partner.Id && !row.IsHidden && row.ImageUrl == null).Select(row => row.Name).ToListAsync(token);
            if (blocks[0].Rows.FirstOrDefault(row => bare.Contains(row.Name)) is { } popular)
                tips.Add(new("gift", $"Add a photo of “{popular.Name}”", $"Customers take it often ({popular.Text}), but they only see a drawing.", "/Workspace/Catalogue", "Open the catalogue"));
        }

        var photos = partner.PartnerType == "events" ? 3 : await db.GalleryPhotos.CountAsync(row => row.PartnerId == partner.Id, token);
        if (photos < 3 && path.Steps.Count > 1 && path.Steps[1].Value * 4 < path.Steps[0].Value)
            tips.Add(new("eye", $"{InsightMath.Count(path.Suggested, "group")} saw you, {(path.Steps[1].Value == 0 ? "none" : path.Steps[1].Value.ToString("0"))} chose you", "Your page has fewer than three photos. Groups choose places they can picture.", "/Workspace/Gallery", "Add photos"));
        else if (views.Total >= 20 && requests.Count == 0)
            tips.Add(new("eye", $"{views.Total} people opened your page, nobody asked yet", "Look at it the way a group does. Is the price clear? Is it easy to picture the visit?", "/Workspace/Preview", "See your page"));
        return tips.Take(3).ToList();
    }
}
