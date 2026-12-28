using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Requests;

/// <summary>The request list of a partner with its tabs, search, order and pages, and the page of one request.</summary>
public sealed class RequestListService(GatherDbContext db, RequestService requests, ConversationService conversations)
{
    public const int PageSize = 12;

    public async Task<RequestListViewModel> ListAsync(Partner partner, RequestFilter filter, CancellationToken token)
    {
        var now = PartnerVisibility.AmmanNow();
        var today = DateOnly.FromDateTime(now);
        var mine = db.PartnerRequests.AsNoTracking().Where(row => row.PartnerId == partner.Id);
        var over = mine.Where(RequestExpiry.Over(now)).Select(row => row.Id);
        IQueryable<PartnerRequest> View(string? view) => view switch
        {
            "waiting" => mine.Where(row => (row.Status == RequestStatus.New || row.Status == RequestStatus.InProgress) && !over.Contains(row.Id)),
            "upcoming" => mine.Where(row => row.Status == RequestStatus.Confirmed && row.RequestedDate >= today),
            "past" => mine.Where(row => row.Status == RequestStatus.Confirmed && row.RequestedDate < today),
            "ended" => mine.Where(row => !RequestStatus.Live.Contains(row.Status) || over.Contains(row.Id)),
            _ => mine
        };

        var counts = new Dictionary<string, int>();
        foreach (var (id, _) in RequestFilter.Views) counts[id] = await View(id).CountAsync(token);
        // Without a choice the list opens where something is, starting with what waits for an answer.
        if (RequestFilter.Views.All(view => view.Id != filter.View))
            filter.View = RequestFilter.Views.FirstOrDefault(view => counts[view.Id] > 0).Id ?? "waiting";
        if (RequestFilter.Sorts.All(sort => sort.Id != filter.Sort)) filter.Sort = "newest";

        var query = View(filter.View);
        filter.Q = filter.Q?.Trim() is { Length: > 0 } text ? text[..Math.Min(text.Length, 80)] : null;
        if (filter.Q is { } q)
            query = query.Where(row => row.Room.Name.Contains(q) || row.RequestedByUser.FullName.Contains(q) || row.Note!.Contains(q) ||
                row.Session!.Activity.Name.Contains(q) || row.Tour!.Name.Contains(q) || row.GuidePlace!.Place.Name.Contains(q));

        var found = await query.CountAsync(token);
        var pages = Math.Max(1, (found + PageSize - 1) / PageSize);
        filter.Page = Math.Clamp(filter.Page, 1, pages);
        var ordered = (filter.Sort, filter.View) switch
        {
            ("date", "past" or "ended") => query.OrderByDescending(row => row.RequestedDate).ThenByDescending(row => row.RequestedTime),
            ("date", _) => query.OrderBy(row => row.RequestedDate).ThenBy(row => row.RequestedTime),
            ("size", _) => query.OrderByDescending(row => row.GroupSize).ThenByDescending(row => row.CreatedAt),
            _ => query.OrderByDescending(row => row.CreatedAt)
        };
        var rows = await ordered.ThenByDescending(row => row.Id).Skip((filter.Page - 1) * PageSize).Take(PageSize)
            .Select(row => new
            {
                row.Id, Room = row.Room.Name, From = row.RequestedByUser.FullName, row.RequestedDate, row.RequestedTime, row.GroupSize, row.Status, row.CreatedAt,
                Detail = row.Session != null ? row.Session.Activity.Name : row.Tour != null ? row.Tour.Name : row.GuidePlace != null ? row.GuidePlace.Place.Name : null, row.Intent, Turn = row.Studio == null ? null : row.Studio.Turn,
                Last = row.RequestMessages.OrderByDescending(message => message.CreatedAt).ThenByDescending(message => message.Id)
                    .Select(message => new { message.Side, message.Body }).FirstOrDefault(),
                Unread = row.RequestMessages.Any(message => message.Side == "group" && message.ReadAt == null)
            }).ToListAsync(token);

        return new RequestListViewModel
        {
            Filter = filter, Counts = counts, Found = found, Pages = pages,
            Rows = rows.Select(row =>
            {
                var status = RequestExpiry.IsOver(row.Status, row.RequestedDate, row.RequestedTime, now) ? RequestStatus.Expired : row.Status;
                return new RequestRow(row.Id, row.Room, row.From, row.RequestedDate, row.RequestedTime, row.GroupSize, status,
                    status == RequestStatus.InProgress && row.Intent == "brief" ? row.Turn switch { null => "Accepted", EventStudio.Organiser => "Your turn", _ => "Their turn" } : RequestStatus.Label(status),
                    row.Detail, row.Last is null ? null : (row.Last.Side == "partner" ? "You: " : "") + row.Last.Body, row.Unread, row.CreatedAt);
            }).ToList()
        };
    }

    /// <summary>Opening the page also marks the group's messages as read.</summary>
    public async Task<RequestPageViewModel?> PageAsync(Partner partner, int id, CancellationToken token)
    {
        if (await requests.InquiryAsync(partner, id, token) is not { } request ||
            await conversations.OpenAsync(id, partner.OwnerId, token) is not { } conversation) return null;
        var facts = await db.PartnerRequests.AsNoTracking().Where(row => row.Id == id).Select(row => new
        {
            row.Status, row.RequestedDate, row.RequestedTime, row.GroupSize, row.VisitMinutes, row.UnitPrice, row.DiscountTitle, row.DiscountPercent, Session = row.Session == null ? null : row.Session.Activity.Name, Language = row.Language == null ? null : row.Language.Name,
            Left = row.Session == null ? (int?)null : row.Session.Capacity - row.Session.SeatsBooked,
            Studio = row.Studio == null ? null : row.Studio.Turn, HasItems = db.EventFeatures.Any(item => item.PartnerId == row.PartnerId && !item.IsHidden),
            Events = row.Events.OrderBy(line => line.CreatedAt).ThenBy(line => line.Id)
                .Select(line => new { line.Kind, line.ToStatus, line.Side, line.CreatedAt }).ToList()
        }).SingleAsync(token);
        var status = RequestExpiry.IsOver(facts.Status, facts.RequestedDate, facts.RequestedTime, PartnerVisibility.AmmanNow())
            ? RequestStatus.Expired : facts.Status;

        var room = partner.PartnerType == "restaurant" && RequestStatus.IsPending(status) && facts.RequestedTime is { } arrival
            ? (await SeatPlan.LoadAsync(db, partner.Id, facts.RequestedDate, token)).FreeDuring(facts.RequestedDate, arrival, facts.VisitMinutes) : null;
        var happened = facts.Events.Select(line => new ThreadLine(null, RequestText.Happened(line.Kind, line.ToStatus, line.Side, partner.PartnerType == "events"), line.CreatedAt, StatusTone.Of(line.ToStatus)));
        var messages = conversation.Messages.Select(line => new ThreadLine(line.Side, line.Text, line.At));
        return new RequestPageViewModel
        {
            Request = request, Status = status, Events = partner.PartnerType == "events", ReadOnly = partner.Status != "active",
            CanAnswer = partner.Status == "active" && RequestStatus.IsPending(status), HasItems = facts.HasItems, Turn = facts.Studio,
            Session = facts.Session, SeatsLeft = facts.Left, RoomLeft = room is { } seats ? Math.Max(0, seats) : null,
            Price = facts.UnitPrice, Discount = facts.DiscountPercent is { } percent ? $"With “{facts.DiscountTitle}”, {percent}% off. This group keeps it." : null,
            Language = facts.Language, Thread = happened.Concat(messages).OrderBy(line => line.At).ToList()
        };
    }
}

/// <summary>One line of a request's history in the words of the partner.</summary>
public static class RequestText
{
    public static string Happened(string kind, string status, string side, bool events = false) => (kind, status, side) switch
    {
        ("created", _, _) => "New request",
        ("offer", _, "group") => "The customer sent a new version",
        ("offer", _, _) => "You sent a version",
        ("opened", _, _) => "The customer opened your Event Studio",
        ("approved", _, _) => "You approved the customer’s version",
        ("taken_back", _, "group") => "The customer took a version back",
        ("taken_back", _, _) => "You took a version back",
        (_, RequestStatus.InProgress, _) => events ? "You said yes" : "You started talking",
        (_, RequestStatus.Confirmed, "partner") => "You confirmed",
        (_, RequestStatus.Confirmed, _) => "The customer confirmed the event",
        (_, RequestStatus.Declined, _) => "You declined",
        (_, RequestStatus.Withdrawn, _) => events ? "The customer withdrew" : "The group withdrew",
        (_, RequestStatus.Cancelled, _) => "You cancelled",
        (_, RequestStatus.Expired, _) => "Expired without an answer",
        _ => "The group chose someone else"
    };
}
