using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Events;
using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data.Seeding;

/// <summary>Events of the example year: one customer, up to three organisers, one studio with each of them, and one agreement.</summary>
internal sealed partial class DemoHistoryWriter
{
    private const int EventCount = 165;
    private Dictionary<int, List<EventFeature>> catalogue = [];
    private Dictionary<int, EventSettings> rules = [];

    private async Task EventsAsync()
    {
        var organisers = partners.Where(row => row.PartnerType == "events").ToList();
        catalogue = (await db.EventFeatures.AsNoTracking().Where(row => !row.IsHidden).OrderBy(row => row.Id).ToListAsync()).GroupBy(row => row.PartnerId).ToDictionary(row => row.Key, row => row.ToList());
        rules = await db.EventSettings.AsNoTracking().ToDictionaryAsync(row => row.PartnerId);
        organisers = organisers.Where(row => catalogue.ContainsKey(row.Id) && rules.ContainsKey(row.Id)).ToList();
        if (organisers.Count == 0) return;
        var occasions = await db.Tags.Where(row => row.Kind == "occasion").ToDictionaryAsync(row => row.Name, row => row.Id);
        var booked = new HashSet<(int Partner, DateOnly Day)>();
        // Fixed moments at the end: every organiser has new requests and open studios today.
        for (var index = 0; index < EventCount + 12; index++)
        {
            var fresh = index >= EventCount;
            var sent = !fresh ? Moment() : now.AddHours(-(index % 3 == 0 ? random.Next(1, 20) : random.Next(60, 200)));
            Event(organisers, occasions, booked, sent, fresh);
        }
        foreach (var partner in organisers)
            foreach (var (past, index) in DemoWords.PastEvents.Select((past, index) => (past, index)))
            {
                var held = today.AddDays(-35 - index * 70 - partner.Id % 7 * 4);
                var row = new PartnerEvent { PartnerId = partner.Id, Title = past.Title, HeldOn = held, Description = past.Story };
                row.GalleryPhotos.Add(new GalleryPhoto { Scene = Helpers.PhotoChoices.EventScenes[(index + partner.Id) % 4], Palette = "sunset", Caption = past.Title });
                db.PartnerEvents.Add(row);
            }
    }

    private void Event(List<Partner> organisers, Dictionary<string, int> occasions, HashSet<(int, DateOnly)> booked, DateTime sent, bool fresh)
    {
        sent = Awake(sent);
        var first = Pick(organisers);
        var city = EventCityIds(first) is { Count: > 0 } cities ? Pick(cities) : first.CityId;
        var day = LocalDay(sent).AddDays(random.Next(14, 50));
        if (day.DayOfWeek is not (DayOfWeek.Thursday or DayOfWeek.Friday or DayOfWeek.Saturday) && Chance(.7)) day = day.AddDays(((int)DayOfWeek.Friday - (int)day.DayOfWeek + 7) % 7);
        var time = Pick(new TimeOnly[] { new(14, 0), new(16, 0), new(17, 0), new(18, 0), new(19, 0) });
        var guests = (short)(random.Next(3, 15) * 10);
        var group = Group(random.Next(3, 8), sent, day);
        if (group.Count < 3) return;
        var (occasion, name) = Pick(DemoWords.Events);
        var budget = Math.Round((decimal)(guests * (9 + random.NextDouble() * 9) + 250) / 50) * 50;
        var room = NewRoom("other", [name], [group[0]], sent.AddMinutes(-random.Next(10, 600)), day, day, city);
        (room.OccasionId, room.EventBudget, room.GuestCount, room.EventTime, room.Note) = (occasions.TryGetValue(occasion, out var id) ? id : occasions.Values.First(), budget, guests, time, Pick(DemoWords.EventNotes));
        (room.PlanningStage, room.Support) = (Pick(new[] { "scratch", "venue_chosen", "finishing" }), Pick(new[] { "full", "venue_setup", "decorations" }));

        var visit = Utc(day, time);
        var asked = organisers.Where(row => EventCityIds(row).Contains(city) && (row.MaxGroup ?? 1000) >= guests).OrderBy(row => row == first ? 0 : 1).ToList();
        if (asked.Count == 0) { rooms.Remove(room); return; }
        var agrees = !fresh && Chance(.88);
        var studios = new List<PartnerRequest>();
        foreach (var partner in asked)
        {
            var request = new PartnerRequest
            {
                Room = room, PartnerId = partner.Id, RequestedBy = group[0].Id, Intent = "brief", RequestedDate = day, RequestedTime = time, GroupSize = guests, TotalBudget = budget, Note = room.Note, CreatedAt = sent, UpdatedAt = sent
            };
            request.Created(group[0].Id);
            room.PartnerRequests.Add(request);
            requests.Add(request);
            var answer = Awake(sent + Delay(Pace(partner) * 2));
            if (answer > now) continue;
            if (Chance(.05)) { if (visit < now) request.MoveTo(RequestStatus.Expired, null, "system", visit.AddMinutes(5)); else request.MoveTo(RequestStatus.Declined, partner.OwnerId, "partner", answer, Pick(DemoWords.TooFar)); continue; }
            if (booked.Contains((partner.Id, day)) || Chance(.09)) { request.MoveTo(RequestStatus.Declined, partner.OwnerId, "partner", answer, Pick(DemoWords.TooFar)); continue; }
            request.MoveTo(RequestStatus.InProgress, partner.OwnerId, "partner", answer);
            var opens = Awake(answer.AddHours(random.Next(1, 20)));
            if (opens > now || Chance(.07)) continue;
            Studio(request, partner, opens);
            studios.Add(request);
        }

        // One agreement at most. The others learn that the customer chose someone else.
        var ready = studios.Where(row => row.Proposals.Count > 0).OrderBy(_ => random.Next()).FirstOrDefault(row => row.Proposals.Last().OrganiserApprovedAt is not null && row.Proposals.Last().Total <= budget * 1.3m);
        var end = room.PartnerRequests.Max(row => row.UpdatedAt);
        var yes = ready is null ? end : Awake(end.AddHours(random.Next(2, 30)));
        if (ready is not null && agrees && yes < now && yes < ready.Proposals.Last().ValidUntil && booked.Add((ready.PartnerId, day)))
        {
            var last = ready.Proposals.Last();
            last.CustomerApprovedAt ??= yes;
            last.ExtraAccepted = last.Total > budget ? last.Total - budget : null;
            ready.Intent = "reservation";
            ready.MoveTo(RequestStatus.Confirmed, group[0].Id, "group", yes);
            room.Stage = "final";
            foreach (var other in room.PartnerRequests.Where(row => RequestStatus.IsPending(row.Status))) other.MoveTo(RequestStatus.Closed, group[0].Id, "group", yes);
            // Guests come after the agreement and only say whether they are there.
            foreach (var guest in group.Skip(1))
            {
                var joins = yes.AddHours(random.Next(1, 60));
                if (joins >= now || joins >= visit) continue;
                room.RoomMembers.Add(new RoomMember { UserId = guest.Id, Role = "guest", Status = "joined", InvitedBy = group[0].Id, CreatedAt = yes.AddMinutes(20), JoinedAt = joins, Rsvp = Chance(.85) ? "going" : "not_going" });
            }
            var cancel = Between(yes.AddDays(1), visit.AddDays(-1));
            if (Chance(.06) && cancel < now && cancel > yes)
            {
                var customer = Chance(.6);
                ready.MoveTo(customer ? RequestStatus.Withdrawn : RequestStatus.Cancelled, customer ? group[0].Id : partners.Single(row => row.Id == ready.PartnerId).OwnerId,
                    customer ? "group" : "partner", cancel, customer ? "We have to move the celebration to another country." : Pick(DemoWords.Cancelled));
                booked.Remove((ready.PartnerId, day));
            }
            else Complete(room, visit);
            return;
        }
        foreach (var open in room.PartnerRequests.Where(row => RequestStatus.IsPending(row.Status)).ToList())
        {
            var leaves = open.UpdatedAt.AddDays(random.Next(2, 7));
            if (!fresh && Chance(.6) && leaves < now && leaves < visit) open.MoveTo(RequestStatus.Withdrawn, group[0].Id, "group", leaves, "We changed our plans.");
            else if (visit < now) open.MoveTo(RequestStatus.Expired, null, "system", visit.AddMinutes(5));
        }
    }

    private static List<int> EventCityIds(Partner partner) =>
        partner.ServiceCityIdsJson is { } json ? System.Text.Json.JsonSerializer.Deserialize<List<int>>(json)! : [partner.CityId];

    /// <summary>The two take turns. Every sent version keeps its own lines and prices.</summary>
    private void Studio(PartnerRequest request, Partner partner, DateTime opened)
    {
        var (customer, guests, rule) = (request.RequestedBy, (int)request.GroupSize, rules[partner.Id]);
        var visit = Utc(request.RequestedDate, request.RequestedTime!.Value);
        request.Studio = new EventStudio { OpenedAt = opened, TurnSince = opened };
        request.MoveTo(RequestStatus.InProgress, customer, "group", opened, kind: "opened");
        var items = catalogue[partner.Id];
        // Chairs, tables and delivery first, then ideas for as long as the customer's budget nearly allows them.
        var basket = items.Where(row => row.AlwaysIncluded || row.Category == "furniture" && row.Unit == "per_item").ToDictionary(row => row, row => Amount(row, guests));
        decimal Cost() => basket.Sum(row => EventCatalog.LineTotal(row.Key.Unit, row.Key.Price, row.Value, guests));
        var limit = request.TotalBudget * (decimal)(.8 + random.NextDouble() * .4);
        foreach (var idea in items.Where(row => !basket.ContainsKey(row)).OrderBy(_ => random.Next()))
        {
            var amount = Amount(idea, guests);
            if (Chance(.75) && Cost() + EventCatalog.LineTotal(idea.Unit, idea.Price, amount, guests) <= limit) basket[idea] = amount;
        }
        var at = opened;
        var turns = Pick(new[] { 1, 2, 2, 3, 3, 4, 5 });
        for (var version = 1; version <= turns; version++)
        {
            at = Awake(at + Delay(9));
            if (at >= now || at >= visit.AddDays(-3)) return;
            var organiser = version % 2 == 1;
            if (version > 1) Change(basket, items, guests);
            var author = organiser ? partner.OwnerId : customer;
            var lines = basket.Select(row => new OfferItem
            {
                Version = version, Kind = EventCatalog.Feature, SourceId = row.Key.Id, Label = row.Key.Name, UnitPrice = row.Key.Price, Unit = row.Key.Unit, Quantity = (short)row.Value,
                LineTotal = EventCatalog.LineTotal(row.Key.Unit, row.Key.Price, row.Value, guests)
            }).ToList();
            var total = lines.Sum(row => row.LineTotal);
            if (total < rule.MinimumOrder) return;
            foreach (var line in lines) request.OfferItems.Add(line);
            request.Proposals.Add(new EventProposal
            {
                Version = version, Side = organiser ? EventStudio.Organiser : EventStudio.Customer, AuthorId = author, Total = total, CreatedAt = at, CancellationPolicy = rule.CancellationPolicy,
                Note = Chance(.7) ? Pick(organiser ? DemoWords.OrganiserNotes : DemoWords.CustomerNotes) : null,
                OrganiserApprovedAt = organiser ? at : null, CustomerApprovedAt = organiser ? null : at, ValidUntil = organiser ? Valid(at) : null
            });
            var includes = string.Join(", ", lines.Select(row => row.Label));
            (request.OfferVersion, request.OfferTotal, request.OfferIncludes, request.OfferDate, request.OfferedAt) = (version, total, includes, request.RequestedDate, at);
            request.MoveTo(RequestStatus.InProgress, author, organiser ? "partner" : "group", at, kind: "offer");
            request.Studio.GiveTurn(organiser ? EventStudio.Customer : EventStudio.Organiser, at);
            if (Chance(.35)) Say(request, author, organiser ? "partner" : "group", organiser ? "Have a look and move things around as you like." : "Thank you, this already looks like us.", at.AddMinutes(1));
        }
        // The organiser agrees to the customer's last version.
        var agreed = Awake(at + Delay(6));
        if (turns % 2 == 1 || agreed >= now || agreed >= visit.AddDays(-2)) return;
        var last = request.Proposals.Last();
        (last.OrganiserApprovedAt, last.ValidUntil) = (agreed, Valid(agreed));
        request.MoveTo(RequestStatus.InProgress, partner.OwnerId, "partner", agreed, kind: "approved");
        request.Studio.GiveTurn(EventStudio.Customer, agreed);

        DateTime Valid(DateTime from) => from.AddDays(rule.OfferDays) < visit ? from.AddDays(rule.OfferDays) : visit;
    }

    private int Amount(EventFeature item, int guests)
    {
        var wanted = item.Unit switch
        {
            "per_event" => 1, "per_guest" => 1, "per_hour" => random.Next(2, 6),
            _ when item.Name.Contains("chair", StringComparison.OrdinalIgnoreCase) => guests,
            _ when item.Name.Contains("table", StringComparison.OrdinalIgnoreCase) => (int)Math.Ceiling(guests / 9m),
            _ => random.Next(1, 7)
        };
        return item.Unit == "per_item" && item.Available is { } stock ? Math.Min(wanted, stock) : wanted;
    }

    /// <summary>The next version always differs: something new, something less, or another number.</summary>
    private void Change(Dictionary<EventFeature, int> basket, List<EventFeature> items, int guests)
    {
        var free = items.Where(row => !basket.ContainsKey(row)).ToList();
        var loose = basket.Keys.Where(row => !row.AlwaysIncluded && row.Category != "furniture").ToList();
        if (loose.Count > 2 && Chance(.5)) basket.Remove(Pick(loose));
        else if (free.Count > 0) { var item = Pick(free); basket[item] = Amount(item, guests); }
        else basket.Remove(Pick(loose));
        if (basket.Keys.FirstOrDefault(row => row.Unit == "per_hour") is { } hours && Chance(.4)) basket[hours] = Math.Min(8, basket[hours] + 1);
    }
}
