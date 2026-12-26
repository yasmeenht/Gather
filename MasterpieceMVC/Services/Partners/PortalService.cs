using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Requests;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

/// <summary>The sidebar and the Overview of the partner portal. Every number is counted from saved rows of this one partner.</summary>
public sealed class PortalService(GatherDbContext db, SubscriptionService subscriptions)
{
    private const int DaysAhead = 14;

    public async Task<PortalNav?> NavAsync(int userId, int? partnerId, CancellationToken token)
    {
        // The same business as HubService.MineAsync: the one of the newest approved or waiting application.
        var application = partnerId is null ? await db.PartnerApplications.Where(row => row.UserId == userId)
            .OrderByDescending(row => row.Status == "approved" || row.Status == "pending")
            .ThenByDescending(row => row.SubmittedAt).ThenByDescending(row => row.Id).Select(row => (int?)row.Id).FirstOrDefaultAsync(token) : null;
        var waiting = RequestExpiry.Waiting(PartnerVisibility.AmmanNow());
        var visible = PartnerVisibility.IsVisible(PartnerVisibility.AmmanToday());
        var partner = await db.Partners.AsNoTracking()
            .Where(row => row.OwnerId == userId && (partnerId == null ? row.ApplicationId == application : row.Id == partnerId))
            .Select(row => new { row.Id, row.Name, row.PartnerType, row.Status, Live = db.Partners.Where(visible).Any(item => item.Id == row.Id),
                row.AcceptGroups,
                New = db.PartnerRequests.Where(waiting).Count(request => request.PartnerId == row.Id && request.Status == RequestStatus.New),
                Notices = db.Notifications.Count(notice => notice.UserId == userId && notice.PartnerId == row.Id && notice.ReadAt == null) })
            .SingleOrDefaultAsync(token);
        return partner is null ? null : new(partner.Id, partner.Name, PartnerTypeCatalog.Find(partner.PartnerType)!, partner.Live,
            partner.Status != "active", !partner.AcceptGroups, partner.New, partner.Notices, Sections(partner.PartnerType));
    }

    public static IReadOnlyList<PortalSection> Sections(string type)
    {
        PortalSection offers = type switch
        {
            "restaurant" => new("Menu & offers", "food", [new("Menu", "Menu"), new("Offers", "Group offers")]),
            "activity" => new("Activities", "run", [new("Activities", "Activities"), new("Sessions", "Sessions")]),
            "guide" => new("Tours", "compass", [new("Tours", "Tours"), new("TourDates", "Fixed dates")]),
            _ => new("Services", "gift", [new("Catalogue", "Catalogue"), new("Packages", "Packages"), new("EventRules", "Your rules"), new("PastEvents", "Past events")])
        };
        List<PortalPage> business = type == "events" ? [new("About", "About")] : [new("Profile", "Profile"), new("Gallery", type == "guide" ? "Portfolio" : "Photos")];
        business.Add(new("Preview", "How groups see you"));
        business.Add(new("Subscription", "Subscription", "Partners"));
        return
        [
            new("Overview", "home", [new("Overview", "Overview")]),
            new("Requests", "mail", [new("Requests", "Requests")]),
            new("Calendar", "cal", type switch
            {
                "restaurant" => [new("Calendar", "Calendar"), new("Seats", "Seats for groups")],
                "guide" => [new("Calendar", "Calendar"), new("Availability", "Working hours")],
                _ => [new("Calendar", "Calendar")]
            }),
            offers,
            new("Insights", "chart", [new("Insights", "Insights")]),
            new("Business", "user", business)
        ];
    }

    public async Task<OverviewViewModel> OverviewAsync(Partner partner, string ownerName, CancellationToken token)
    {
        var now = PartnerVisibility.AmmanNow();
        var today = DateOnly.FromDateTime(now);
        var type = PartnerTypeCatalog.Find(partner.PartnerType)!;
        var bookings = await BookingsAsync(partner, today, token);
        return new OverviewViewModel
        {
            PartnerName = partner.Name,
            FirstName = ownerName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "",
            Type = type,
            Now = now,
            Bookings = bookings,
            Days = await DaysAsync(partner, today, bookings, token),
            Figures = await FiguresAsync(partner, today, bookings, token),
            Ready = await ReadyAsync(partner, token),
            Tasks = await TasksAsync(partner, today, token),
            Recent = await RecentAsync(partner, token)
        };
    }

    private async Task<IReadOnlyList<UpcomingBooking>> BookingsAsync(Partner partner, DateOnly today, CancellationToken token)
    {
        var rows = await db.PartnerRequests.AsNoTracking()
            .Where(row => row.PartnerId == partner.Id && row.Status == RequestStatus.Confirmed && row.Room.Stage != "done" &&
                row.RequestedDate >= today)
            .Select(row => new { row.Id, Date = row.RequestedDate, row.RequestedTime, Room = row.Room.Name, row.GroupSize,
                Detail = row.Session != null ? row.Session.Activity.Name : row.Tour != null ? row.Tour.Name : row.GuidePlace != null ? row.GuidePlace.Place.Name : null })
            .ToListAsync(token);
        // Seats typed in by the partner belong to their day too.
        var byHand = partner.PartnerType != "activity" ? [] : await db.SessionBookings.AsNoTracking()
            .Where(row => row.RequestId == null && row.ReleasedAt == null && row.Session.Status == "open" && row.Session.SessionDate >= today &&
                row.Session.Activity.Listing.PartnerId == partner.Id)
            .Select(row => new { row.GuestName, row.Seats, row.Session.SessionDate, row.Session.StartTime, row.Session.Activity.Name }).ToListAsync(token);
        return rows.Select(row => new UpcomingBooking(row.Id, row.Date, row.RequestedTime, row.Room, row.GroupSize, row.Detail))
            .Concat(byHand.Select(row => new UpcomingBooking(null, row.SessionDate, row.StartTime, row.GuestName ?? "Walk-in", row.Seats, row.Name)))
            .OrderBy(row => row.Date).ThenBy(row => row.Time).ThenBy(row => row.Title).ToList();
    }

    private async Task<IReadOnlyList<OverviewDay>> DaysAsync(Partner partner, DateOnly today, IReadOnlyList<UpcomingBooking> bookings, CancellationToken token)
    {
        var end = today.AddDays(DaysAhead);
        var sessions = partner.PartnerType != "activity" ? [] : await db.ActivitySessions.AsNoTracking()
            .Where(row => row.Activity.Listing.PartnerId == partner.Id && row.Status == "open" && row.SessionDate >= today && row.SessionDate < end)
            .GroupBy(row => row.SessionDate)
            .Select(day => new { Date = day.Key, Seats = day.Sum(row => (int)row.SeatsBooked), Room = day.Sum(row => (int)row.Capacity) })
            .ToDictionaryAsync(row => row.Date, token);
        return Enumerable.Range(0, DaysAhead).Select(offset =>
        {
            var date = today.AddDays(offset);
            var mine = bookings.Where(row => row.Date == date).ToList();
            var session = sessions.GetValueOrDefault(date);
            return new OverviewDay(date, session?.Seats ?? mine.Sum(row => row.People), mine.Count, session?.Room);
        }).ToList();
    }

    private async Task<IReadOnlyList<OverviewFigure>> FiguresAsync(Partner partner, DateOnly today, IReadOnlyList<UpcomingBooking> bookings, CancellationToken token)
    {
        var requests = db.PartnerRequests.Where(row => row.PartnerId == partner.Id);
        var waiting = await requests.CountAsync(RequestExpiry.Waiting(PartnerVisibility.AmmanNow()), token);
        var groups = bookings.Where(row => row.RequestId.HasValue).ToList();
        List<OverviewFigure> figures =
        [
            new(waiting.ToString(), waiting == 1 ? "request open" : "requests open"),
            new(groups.Count.ToString(), groups.Count == 1 ? "group confirmed" : "groups confirmed", groups.Count == 0 ? null : $"{groups.Sum(row => row.People)} people")
        ];
        if (partner.PartnerType == "activity")
        {
            var seats = await db.ActivitySessions.Where(row => row.Activity.Listing.PartnerId == partner.Id && row.Status == "open" &&
                    row.SessionDate >= today && row.SessionDate < today.AddDays(DaysAhead))
                .GroupBy(_ => 1).Select(all => new { Booked = all.Sum(row => (int)row.SeatsBooked), Room = all.Sum(row => (int)row.Capacity) }).SingleOrDefaultAsync(token);
            if (seats is { Room: > 0 }) figures.Add(new($"{seats.Booked * 100 / seats.Room}%", "of seats filled", "next two weeks"));
        }
        // An average of one or two groups says nothing about a business.
        var sizes = await requests.Where(row => row.Status == RequestStatus.Confirmed).Select(row => (int)row.GroupSize).ToListAsync(token);
        if (sizes.Count >= 3) figures.Add(new(PageText.Number(Math.Round((decimal)sizes.Average(), 1)), "people in a usual group", $"from {sizes.Count} bookings"));
        return figures;
    }

    /// <summary>What a complete page has. The same rules as publishing, plus a few that help groups decide.</summary>
    private async Task<IReadOnlyList<ReadyItem>> ReadyAsync(Partner partner, CancellationToken token)
    {
        if (partner.PartnerType == "events")
        {
            var events = await db.Partners.Where(row => row.Id == partner.Id).Select(row => new
            {
                Rules = db.EventSettings.Any(item => item.PartnerId == row.Id), Photos = db.EventFeatures.Count(item => item.PartnerId == row.Id && !item.IsHidden && item.ImageUrl != null),
                Extras = db.EventFeatures.Count(item => item.PartnerId == row.Id && !item.IsHidden),
                Past = db.PartnerEvents.Count(item => item.PartnerId == row.Id)
            }).SingleAsync(token);
            return
            [
                new("Contact details", partner.Phone != "" && partner.Email != "", "About"),
                new("Cities you serve", partner.ServiceCityIdsJson is not (null or "[]"), "About"),
                new("Six items in your catalogue", events.Extras >= 6, "Catalogue"),
                new("Photos of three items", events.Photos >= 3, "Catalogue"),
                new("Your rules for events", events.Rules, "EventRules"),
                new("One past event", events.Past > 0, "PastEvents")
            ];
        }

        var counts = await db.Partners.Where(row => row.Id == partner.Id).Select(row => new
        {
            Photos = row.GalleryPhotos.Count, Hours = row.PartnerHours.Count(day => !day.IsClosed && day.OpensAt != null),
            Languages = row.PartnerTags.Count(tag => tag.Tag.Kind == "language"),
            Dishes = row.Listings.Count(item => item.MenuItem != null && item.Moderation == "visible"),
            Activities = row.Listings.Count(item => item.Activity != null && item.Activity.Status == "active" && item.Moderation == "visible"),
            Tours = row.Listings.Count(item => item.Tour != null && item.Tour.Status == "active" && item.Moderation == "visible")
        }).SingleAsync(token);
        List<ReadyItem> items =
        [
            new("Your story, in a few sentences", (partner.Description ?? "").Trim().Length >= 40, "Profile"),
            new("Three photos or more", counts.Photos >= 3, "Gallery")
        ];
        switch (partner.PartnerType)
        {
            case "restaurant":
                items.Add(new("Five dishes on the menu", counts.Dishes >= 5, "Menu"));
                items.Add(new("Opening hours", counts.Hours > 0, "Profile"));
                items.Add(new("The group sizes you take", partner.MinGroup.HasValue && partner.MaxGroup.HasValue, "Profile"));
                break;
            case "activity":
                items.Add(new("One active activity", counts.Activities > 0, "Activities"));
                items.Add(new("Opening hours", counts.Hours > 0, "Profile"));
                break;
            default:
                items.Add(new("One tour groups can book", counts.Tours > 0, "Tours"));
                items.Add(new("The days and hours you work", counts.Hours > 0, "Availability"));
                items.Add(new("The languages you speak", counts.Languages > 0, "Profile"));
                items.Add(new("Your years of experience", partner.ExperienceYears is > 0, "Profile"));
                break;
        }
        return items;
    }

    private async Task<IReadOnlyList<OverviewTask>> TasksAsync(Partner partner, DateOnly today, CancellationToken token)
    {
        var tasks = new List<OverviewTask>();
        // A suspended partner can only read, so nothing else is asked of them.
        if (partner.Status != "active")
            return [new("shield", "Your business is suspended", partner.SuspensionReason ?? "Gather paused it. Everything is kept, but nothing can be changed.", "/Workspace/Preview", "See your page", true)];

        var waiting = await db.PartnerRequests.Where(RequestExpiry.Waiting(PartnerVisibility.AmmanNow())).Where(row => row.PartnerId == partner.Id && row.Status == RequestStatus.New)
            .OrderBy(row => row.CreatedAt).Select(row => new { row.Id, row.CreatedAt, Room = row.Room.Name }).ToListAsync(token);
        if (waiting.Count > 0)
            tasks.Add(new("mail", waiting.Count == 1 ? $"“{waiting[0].Room}” is waiting for an answer" : $"{waiting.Count} groups are waiting for an answer",
                $"{(waiting.Count == 1 ? "Asked" : "The first one asked")} {PageText.Ago(waiting[0].CreatedAt)}.", waiting.Count == 1 ? $"/Workspace/Conversation/{waiting[0].Id}" : "/Workspace/Requests?view=waiting", "Answer", true));
        if (partner.PartnerType == "events")
        {
            var turns = await db.EventStudios.Where(row => row.Request.PartnerId == partner.Id && row.Request.Status == RequestStatus.InProgress && row.Turn == EventStudio.Organiser && row.Request.RequestedDate >= today)
                .OrderBy(row => row.TurnSince).Select(row => new { row.RequestId, row.TurnSince, Room = row.Request.Room.Name }).ToListAsync(token);
            if (turns.Count > 0)
                tasks.Add(new("gift", turns.Count == 1 ? $"Your turn in the studio of “{turns[0].Room}”" : $"Your turn in {turns.Count} studios",
                    $"Waiting for you since {PageText.Ago(turns[0].TurnSince)}.", PageLinks.Studio(turns[0].RequestId), "Open the studio", true));
            if (partner.IsPublished && !await db.EventFeatures.AnyAsync(row => row.PartnerId == partner.Id && !row.IsHidden, token))
                tasks.Add(new("gift", "Your catalogue is empty", "In an Event Studio, customers build their event from the items in it.", "/Workspace/Catalogue", "Add items", true));
        }
        if (!partner.AcceptGroups)
            tasks.Add(new("moon", "New requests are paused", "Groups do not get you as a suggestion until you switch them on again.", "/Workspace/Calendar", "Calendar"));

        var state = (await subscriptions.MineAsync(partner.Id, partner.OwnerId, token))?.State;
        var subscription = HubService.SubscriptionUrl(partner.Id);
        if (state is not null && state.Status != "active")
            tasks.Add(state.Status == "pending" ? new("clock", "Gather is checking your subscription", "Your page goes live after that.", subscription, "See it")
                : new("ticket", state.Status == "expired" ? "Your subscription has ended" : "Start your subscription", "Groups can only find you while it is active.", subscription, "Choose a plan", true));
        else if (state is { DaysLeft: <= 7, Pending: null })
            tasks.Add(new("ticket", $"Your subscription ends in {state.DaysLeft} {(state.DaysLeft == 1 ? "day" : "days")}", "Renew it to stay visible.", subscription, "Renew", true));
        if (state?.Status == "active" && !partner.IsPublished)
            tasks.Add(new("eye", "Your page is still a draft", "Look at it once more, then publish it.", "/Workspace/Preview", "Review", true));

        var openOffers = await db.GroupOffers.CountAsync(row => row.PartnerId == partner.Id && row.MenuItemId == null && !row.TermsChecked &&
            row.EndedAt == null && row.EndsOn >= today && row.Listing.Moderation == "visible", token);
        if (openOffers > 0)
            tasks.Add(new("ticket", openOffers == 1 ? "Check the conditions of an offer" : $"Check the conditions of {openOffers} offers",
                "Gather takes an offer off a group’s price only after you say who gets it and when.", "/Workspace/Offers", "Check"));

        var hidden = await db.Listings.CountAsync(row => row.PartnerId == partner.Id && row.Moderation == "hidden" && row.ModeratedBy != null, token);
        if (hidden > 0)
            tasks.Add(new("shield", hidden == 1 ? "Gather hid one of your listings" : $"Gather hid {hidden} of your listings", "Open it to read why and ask for a review.",
                "/Workspace/" + PortalPages(partner.PartnerType), "Open"));
        if (partner.PartnerType == "activity" && partner.IsPublished &&
            !await db.ActivitySessions.AnyAsync(row => row.Activity.Listing.PartnerId == partner.Id && row.Status == "open" && row.SessionDate >= today, token))
            tasks.Add(new("cal", "No upcoming sessions", "Groups can only book a session that is in your calendar.", "/Workspace/Sessions", "Add one"));
        if (partner.PartnerType == "guide")
        {
            var tours = await db.TourPackages.Where(row => row.PartnerId == partner.Id && row.Status == "active" && row.Listing.Moderation == "visible")
                .Select(row => new { row.Name, Dates = !row.FixedDates || row.Departures.Any(date => date.Status == "open" && date.StartsOn >= today) }).ToListAsync(token);
            if (tours.Count == 0) tasks.Add(new("compass", "Create a tour", "Gather suggests tours to groups. Without one, no group can find you.", "/Workspace/Tour", "Create", true));
            else if (tours.FirstOrDefault(row => !row.Dates) is { } empty)
                tasks.Add(new("cal", $"“{empty.Name}” has no dates", "Groups can only join a date that is in your calendar.", "/Workspace/TourDates", "Add one"));
        }
        return tasks;
    }

    private static string PortalPages(string type) => Sections(type)[3].Pages[0].Action;

    private async Task<IReadOnlyList<ActivityLine>> RecentAsync(Partner partner, CancellationToken token)
    {
        var rows = await db.RequestEvents.AsNoTracking().Where(row => row.Request.PartnerId == partner.Id && row.Kind != "imported")
            .OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id).Take(6)
            .Select(row => new { row.RequestId, row.Kind, row.ToStatus, row.Side, row.CreatedAt, Room = row.Request.Room.Name }).ToListAsync(token);
        return rows.Select(row => new ActivityLine(row.RequestId, RequestText.Happened(row.Kind, row.ToStatus, row.Side, partner.PartnerType == "events"), row.Room, row.CreatedAt, StatusTone.Of(row.ToStatus))).ToList();
    }
}
