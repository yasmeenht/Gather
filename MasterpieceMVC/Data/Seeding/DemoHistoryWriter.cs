using System.Text.Json;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Tours;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data.Seeding;

/// <summary>
/// Builds the example year in memory, by the same rules as the services: one answer per request, no more seats than there are,
/// one confirmed tour per guide and day, and never a step that lies in the future.
/// </summary>
internal sealed partial class DemoHistoryWriter(GatherDbContext db, DateTime now, DateTime start, Random random, List<DemoPerson> people)
{
    private readonly List<Room> rooms = [];
    private readonly List<PartnerRequest> requests = [];
    private readonly HashSet<(int Person, DateOnly Day)> busyDays = [];
    private readonly DateOnly today = DateOnly.FromDateTime(PartnerVisibility.ToAmman(now));
    private List<Partner> partners = [];
    private Dictionary<string, PreferenceOption[]> options = [];

    /// <summary>One place that can be suggested and booked: a restaurant, an activity session or a tour.</summary>
    private sealed record Offer(Partner Partner, string Title, DateOnly Day, TimeOnly Time, decimal Price, int Minutes,
        ActivitySession? Session = null, TourFacts? Tour = null, TourDeparture? Departure = null, BillOffer? Discount = null);

    public async Task<Dictionary<string, int>> WriteAsync()
    {
        partners = await db.Partners.Include(row => row.Owner).Where(row => row.IsPublished && row.Status == "active" && row.Owner.Email!.EndsWith(DemoHistory.Domain))
            .OrderBy(row => row.Id).ToListAsync();
        options = (await db.PreferenceOptions.AsNoTracking().OrderBy(row => row.Id).ToListAsync()).GroupBy(row => row.GatherType).ToDictionary(row => row.Key, row => row.ToArray());
        await PrepareAsync();
        foreach (var partner in partners.Where(row => row.PartnerType != "events")) Visits(partner);
        await EventsAsync();
        db.Rooms.AddRange(rooms);
        await db.SaveChangesAsync();
        // Only now do requests have their numbers.
        Notify();
        await ClosuresAsync();
        Views();
        await db.SaveChangesAsync();
        return new()
        {
            ["gathers"] = rooms.Count, ["requests"] = requests.Count, ["confirmed"] = requests.Count(row => row.Status == RequestStatus.Confirmed),
            ["suggestions"] = rooms.Sum(row => row.Recommendations.Count), ["studios"] = requests.Count(row => row.Studio is not null),
            ["messages"] = requests.Sum(row => row.RequestMessages.Count)
        };
    }

    // ---------- chance and time ----------

    private T Pick<T>(IReadOnlyList<T> list) => list[random.Next(list.Count)];
    private bool Chance(double share) => random.NextDouble() < share;
    private DateTime Between(DateTime from, DateTime until) => until <= from ? from : from.AddSeconds(random.NextDouble() * (until - from).TotalSeconds);
    private static DateTime Utc(DateOnly day, TimeOnly time) => DateTime.SpecifyKind(day.ToDateTime(time).AddHours(-3), DateTimeKind.Utc);
    private static DateOnly LocalDay(DateTime utc) => DateOnly.FromDateTime(PartnerVisibility.ToAmman(utc));
    private static string Name(string pattern, string first) => string.Format(System.Globalization.CultureInfo.InvariantCulture, pattern, first);

    /// <summary>More requests every month, more in spring and before the summer ends, and nobody writes at four in the morning.</summary>
    private DateTime Moment()
    {
        double[] season = [.75, .7, .85, 1, 1.05, .95, 1, 1.05, .9, .85, .8, .95];
        while (true)
        {
            var at = Between(start, now.AddMinutes(-30));
            var local = PartnerVisibility.ToAmman(at);
            if (local.Hour is >= 1 and < 8) continue;
            if (Chance((.45 + .55 * (at - start) / (now - start)) * season[local.Month - 1])) return at;
        }
    }

    /// <summary>Most answers come within a few hours, a few after days.</summary>
    private TimeSpan Delay(double medianHours)
    {
        var normal = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        return TimeSpan.FromHours(Math.Clamp(medianHours * Math.Exp(normal * .9), .1, 70));
    }

    /// <summary>People sleep: what would fall between one and eight in the morning moves to after breakfast.</summary>
    private DateTime Awake(DateTime at)
    {
        var local = PartnerVisibility.ToAmman(at);
        if (local.Hour is < 1 or >= 8) return at;
        var morning = at.AddMinutes((8 - local.Hour) * 60 - local.Minute + random.Next(3, 90));
        return morning < now ? morning : at;
    }

    private static double Pace(Partner partner) => 1.5 + partner.Id * 7 % 5 * 1.3;

    // ---------- a group and its plan ----------

    private List<DemoPerson> Group(int size, DateTime at, DateOnly day)
    {
        var free = people.Where(row => row.Joined < at.AddDays(-9) && !busyDays.Contains((row.Id, day))).ToList();
        var chosen = new List<DemoPerson>();
        while (chosen.Count < size && free.Count > 0)
        {
            var ticket = random.Next(free.Sum(row => row.Weight));
            var person = free.First(row => (ticket -= row.Weight) < 0);
            free.Remove(person);
            chosen.Add(person);
            busyDays.Add((person.Id, day));
        }
        return chosen;
    }

    private Room NewRoom(string type, string[] names, List<DemoPerson> group, DateTime created, DateOnly first, DateOnly last, int? city)
    {
        var room = new Room
        {
            JoinCode = JoinCode.New(), CreatedBy = group[0].Id, Name = Name(Pick(names), Pick(group).First), GatherType = type, CreatedAt = created, StartDate = first, EndDate = last,
            CityId = city, Stage = "setup", CoverColor = Pick(new[] { "#3347FF", "#FF6A4D", "#B9A5F5", "#FFD66B", "#7FC8A9" })
        };
        room.RoomMembers.Add(new RoomMember { UserId = group[0].Id, Role = "manager", Status = "joined", CreatedAt = created, JoinedAt = created });
        rooms.Add(room);
        return room;
    }

    /// <summary>The way to a locked plan: answers, three suggestions, a sealed vote, the decision. Every step comes before the next one.</summary>
    private Room Plan(string type, List<DemoPerson> group, DateTime until, IReadOnlyList<Offer> offers, Offer winner, int size, decimal budget, string stage = "final")
    {
        var locked = until.AddMinutes(-random.Next(4, 200));
        var closed = locked.AddMinutes(-random.Next(2, 90));
        var opened = closed.AddMinutes(-random.Next(90, 1500));
        var matched = opened.AddMinutes(-random.Next(3, 150));
        var created = matched.AddMinutes(-random.Next(300, 4000));
        var (first, last) = (offers.Min(row => row.Day), offers.Max(row => row.Day));
        var room = NewRoom(type, type switch { "restaurant" => winner.Time.Hour < 17 ? DemoWords.Lunches : DemoWords.Dinners, "activity" => DemoWords.Fun, _ => DemoWords.Trips }, group, created, first, last, type == "tourism" ? null : winner.Partner.CityId);
        room.WantsGuide = type == "tourism";
        foreach (var person in group.Skip(1))
            room.RoomMembers.Add(new RoomMember { UserId = person.Id, Role = "member", Status = "joined", InvitedBy = group[0].Id, CreatedAt = created.AddMinutes(2), JoinedAt = Between(created.AddMinutes(3), created.AddMinutes(150)) });

        var lowest = random.Next(group.Count);
        foreach (var (member, index) in room.RoomMembers.Select((member, index) => (member, index)))
        {
            var sent = Between(member.JoinedAt!.Value, matched);
            var answers = new Preference { Budget = index == lowest ? budget : budget + 5 * random.Next(0, 4), Region = null, SubmittedAt = sent, UpdatedAt = sent };
            foreach (var day in offers.Select(row => row.Day).Distinct())
            {
                var hours = offers.Where(row => row.Day == day).ToList();
                answers.PreferenceSlots.Add(new PreferenceSlot
                {
                    AvailableOn = day, FromHour = (byte)Math.Clamp(hours.Min(row => row.Time.Hour) - random.Next(0, 2), 9, 23),
                    ToHour = (byte)Math.Min(24, hours.Max(row => row.Time.Hour + row.Minutes / 60 + 1) + random.Next(0, 2))
                });
            }
            foreach (var question in options[type].GroupBy(row => row.Question))
                if (Chance(.85)) answers.PreferenceChoices.Add(new PreferenceChoice { OptionId = Pick(question.ToList()).Id });
            member.Preference = answers;
        }
        room.Stage = "recs";

        var score = random.Next(84, 97);
        foreach (var (offer, index) in offers.Select((offer, index) => (offer, index)))
        {
            int interests = Math.Max(12, 40 - (97 - score) - random.Next(0, 4)), setting = random.Next(9, 16), city = random.Next(11, 16);
            var money = Math.Clamp(score - 5 - interests - setting - city, 8, 25);
            var scores = JsonSerializer.Serialize(new
            {
                parts = new { budget = money, city, interests, setting, @base = 5 }, max = new { budget = 25, city = 15, interests = 40, setting = 15 },
                SuggestedDate = offer.Day, SuggestedTime = offer.Time, RuleReasons = true, DurationMinutes = offer.Minutes,
                Fairness = new { Average = money + city + interests + setting + 5, Lowest = money + city + interests + setting + 5 - random.Next(0, 9), Always = false },
                UnitPrice = offer.Price, ScoringMethod = "deterministic", ConfirmedFree = false, Version = 2,
                Offer = offer.Discount is { } discount ? new { discount.Id, discount.Title, discount.Percent } : null
            });
            room.Recommendations.Add(new Recommendation
            {
                Rank = (byte)(index + 1), PartnerId = offer.Partner.Id, Session = offer.Session, TourId = offer.Tour?.Id, DepartureId = offer.Departure?.Id,
                Title = offer.Title, Area = offer.Tour?.Places[0].Area ?? offer.Partner.Area, MatchScore = (byte)(money + city + interests + setting + 5),
                EstimatedSpend = offer.Price * size, Reasons = "[]", Scores = scores, RuleScores = scores, CreatedAt = matched
            });
            score -= random.Next(3, 9);
        }
        if (stage == "recs") return room;

        var decided = stage == "final";
        var round = new VoteRound { RoundNo = 1, Status = decided ? "decided" : "open", OpenedAt = opened, ClosedAt = decided ? closed : null };
        room.VoteRounds.Add(round);
        var list = room.Recommendations.ToList();
        var chosen = list[offers.ToList().IndexOf(winner)];
        foreach (var option in list) round.VoteRoundOptions.Add(new VoteRoundOption { Recommendation = option, Room = room });
        // The winner needs more votes than any other option, so more than half is always enough.
        var needed = group.Count / 2 + 1;
        foreach (var (member, index) in room.RoomMembers.Select((member, index) => (member, index)))
        {
            if (!decided && index >= needed) break;
            round.Votes.Add(new Vote { Member = member, Room = room, Recommendation = index < needed || Chance(.4) ? chosen : Pick(list), CastAt = Between(opened, closed) });
        }
        room.Stage = "vote";
        if (!decided) return room;

        (chosen.IsFinal, chosen.PlannedDate, chosen.PlannedTime, chosen.LockedBy, chosen.LockedAt) = (true, winner.Day, winner.Time, group[0].Id, locked);
        room.Stage = "final";
        return room;
    }

    /// <summary>After the visit the manager completes the Gather, which opens its album.</summary>
    private void Complete(Room room, DateTime visit)
    {
        var at = visit.AddHours(random.Next(4, 40));
        if (at >= now || !Chance(.95)) return;
        (room.Stage, room.CompletedAt) = ("done", at);
        room.Album = new Album { Title = room.Name, CreatedAt = at, Theme = Pick(new[] { "scrapbook", "sunny", "lilac", "midnight", "garden", "cobalt" }) };
    }

    // ---------- what the request goes through ----------

    private enum Ending { Confirm, Decline, Withdraw, Expire, Cancel, Wait }

    private Ending Draw(DateTime visit) => random.NextDouble() switch
    {
        < .73 => Ending.Confirm, < .83 => Ending.Decline, < .89 => Ending.Withdraw, < .93 when visit < now => Ending.Expire, < .96 => Ending.Cancel, _ => Ending.Confirm
    };

    /// <summary>Moves a new request to its end, as far as the clock allows. Returns true while its seats are taken.</summary>
    private void Settle(PartnerRequest request, Partner partner, DateTime visit, Ending ending)
    {
        var (owner, manager, sent) = (partner.OwnerId, request.RequestedBy, request.CreatedAt);
        request.Created(manager);
        requests.Add(request);
        if (ending == Ending.Wait) { Talk(request, owner, sent, now); return; }
        if (ending == Ending.Expire)
        {
            if (Chance(.3)) request.MoveTo(RequestStatus.InProgress, owner, "partner", Between(sent, visit));
            request.MoveTo(RequestStatus.Expired, null, "system", visit.AddMinutes(random.Next(1, 10)));
            return;
        }

        var answer = Awake(sent + Delay(Pace(partner)));
        var latest = visit.AddHours(-1);
        if (answer > latest) answer = sent + (latest - sent) * .4;
        if (answer > now) { Talk(request, owner, sent, now); return; }
        if (ending == Ending.Withdraw)
        {
            request.MoveTo(RequestStatus.Withdrawn, manager, "group", answer);
            Say(request, manager, "group", "The room manager withdrew this request.", answer);
            return;
        }
        if (Chance(.25)) request.MoveTo(RequestStatus.InProgress, owner, "partner", Between(sent.AddMinutes(1), answer));
        if (ending == Ending.Decline)
        {
            var reason = Pick(DemoWords.Declined);
            request.MoveTo(RequestStatus.Declined, owner, "partner", answer, reason);
            Say(request, owner, "partner", reason, answer);
            return;
        }
        Talk(request, owner, sent, answer);
        request.MoveTo(RequestStatus.Confirmed, owner, "partner", answer);
        if (Chance(.4)) Say(request, owner, "partner", Pick(DemoWords.Welcome), answer.AddMinutes(1));
        var cancel = Awake(Between(answer.AddHours(1), latest));
        if (ending != Ending.Cancel || cancel > now || cancel < answer || cancel > latest) return;
        var why = Pick(DemoWords.Cancelled);
        request.MoveTo(RequestStatus.Cancelled, owner, "partner", cancel, why);
        Say(request, owner, "partner", why, cancel);
    }

    private void Talk(PartnerRequest request, int owner, DateTime from, DateTime until)
    {
        if (!Chance(.45) || until - from < TimeSpan.FromMinutes(12)) return;
        var (ask, answer) = Pick(DemoWords.Talk);
        var at = Awake(Between(from.AddMinutes(5), until.AddMinutes(-5)));
        if (at >= until.AddMinutes(-4)) at = until.AddMinutes(-5);
        Say(request, request.RequestedBy, "group", ask, at);
        if (until >= now && Chance(.5)) return;
        var reply = Awake(Between(at.AddMinutes(1), until.AddMinutes(-1)));
        Say(request, owner, "partner", answer, reply < until ? reply : until.AddMinutes(-1));
    }

    private void Say(PartnerRequest request, int sender, string side, string text, DateTime at)
    {
        if (at > now) at = now.AddMinutes(-1);
        request.RequestMessages.Add(new RequestMessage { SenderId = sender, Side = side, Body = text, CreatedAt = at, ReadAt = Read(at) });
    }

    /// <summary>Old things were read within hours. What came in the last day and a half may still wait.</summary>
    private DateTime? Read(DateTime at)
    {
        var read = at.AddMinutes(random.Next(5, 600));
        return at > now.AddHours(-36) && Chance(.5) || read > now ? null : read;
    }

    // ---------- notices, closed days, page views ----------

    /// <summary>The same notices the services write: every change for the partner, and the last two months for the people.</summary>
    private void Notify()
    {
        var owners = partners.ToDictionary(row => row.Id);
        void Add(int user, int? actor, PartnerRequest? request, Room room, int? partner, string kind, string title, string? detail, DateTime at) => db.Notifications.Add(new Notification
        {
            UserId = user, ActorId = actor, RequestId = request?.Id, RoomId = room.Id, PartnerId = partner, Kind = kind, Title = title, Detail = detail, CreatedAt = at, ReadAt = Read(at)
        });
        foreach (var request in requests)
        {
            var (partner, room, events) = (owners[request.PartnerId], request.Room, request.Intent == "brief" || request.Studio is not null);
            var recent = room.RoomMembers.Where(row => row.Status == "joined" && row.Role != "guest").Select(row => row.UserId!.Value).ToList();
            foreach (var step in request.Events)
            {
                var mine = step.CreatedAt > now.AddDays(-60);
                if (step.Kind == "created") Add(partner.OwnerId, step.ActorId, request, room, partner.Id, "request_status", room.GatherType == "other" ? "New event request" : "New reservation request", room.Name, step.CreatedAt);
                else if (step.ToStatus == RequestStatus.Expired)
                {
                    Add(partner.OwnerId, null, request, room, partner.Id, "request_status", "A request expired without an answer", room.Name, step.CreatedAt);
                    if (mine) Add(request.RequestedBy, null, request, room, null, "request_status", "Your request expired without an answer", partner.Name, step.CreatedAt);
                }
                else if (room.GatherType == "other")
                {
                    var version = request.Proposals.Count(row => row.CreatedAt <= step.CreatedAt);
                    if (step.Side == "group") Add(partner.OwnerId, step.ActorId, request, room, partner.Id, "offer", (step.Kind, step.ToStatus) switch
                    {
                        ("opened", _) => "Your Event Studio is open. Fill the first basket", ("offer", _) => $"Version {version} is waiting for you. Your turn",
                        (_, RequestStatus.Confirmed) => "The event is confirmed", (_, RequestStatus.Closed) => "The customer chose another organiser",
                        _ => request.Events.Any(row => row.ToStatus == RequestStatus.Confirmed) ? "The customer cancelled the event" : "The customer closed this request"
                    }, room.Name, step.CreatedAt);
                    else if (mine) Add(request.RequestedBy, step.ActorId, request, room, null, "offer", (step.Kind, step.ToStatus) switch
                    {
                        ("offer", _) => $"{partner.Name} sent version {version}. Your turn", ("approved", _) => $"{partner.Name} approved version {version}. You can confirm your event",
                        (_, RequestStatus.InProgress) => "An organiser wants to plan your event", (_, RequestStatus.Cancelled) => $"{partner.Name} cancelled your event",
                        _ => $"{partner.Name} cannot take your event"
                    }, step.ToStatus == RequestStatus.InProgress && step.Kind == "status" ? partner.Name : room.Name, step.CreatedAt);
                }
                else if (step.Side == "group") Add(partner.OwnerId, step.ActorId, request, room, partner.Id, "request_status", "Reservation request withdrawn", room.Name, step.CreatedAt);
                else if (mine) foreach (var user in recent) Add(user, step.ActorId, request, room, null, "request_status", "Reservation " + RequestStatus.Label(step.ToStatus).ToLowerInvariant(), partner.Name, step.CreatedAt);
            }
            foreach (var message in request.RequestMessages.Where(row => row.CreatedAt > now.AddDays(-60)))
                if (message.Side == "group") Add(partner.OwnerId, message.SenderId, request, room, partner.Id, "reply", "New reply", room.Name, message.CreatedAt);
                else foreach (var user in recent) Add(user, message.SenderId, request, room, null, "reply", "New reply", room.Name, message.CreatedAt);
        }
        foreach (var room in rooms.Where(row => row.CreatedAt > now.AddDays(-60)))
        {
            var manager = room.CreatedBy;
            foreach (var member in room.RoomMembers.Where(row => row.UserId != manager))
            {
                if (room.VoteRounds.FirstOrDefault() is { } round) Add(member.UserId!.Value, manager, null, room, null, "vote_open", $"{people.First(row => row.Id == manager).First} opened voting", room.Name, round.OpenedAt);
                if (room.Recommendations.FirstOrDefault(row => row.IsFinal) is { } plan) Add(member.UserId!.Value, manager, null, room, null, "plan_locked", "The final plan is locked", room.Name, plan.LockedAt!.Value);
            }
        }
    }

    /// <summary>A few days off in the past and one ahead, never on a day with a booking.</summary>
    private async Task ClosuresAsync()
    {
        var sessions = (await db.ActivitySessions.AsNoTracking().Select(row => new { row.Activity.Listing.PartnerId, row.SessionDate }).ToListAsync()).Select(row => (row.PartnerId, row.SessionDate));
        var dates = (await db.TourDepartures.AsNoTracking().Select(row => new { row.Tour.PartnerId, row.StartsOn }).ToListAsync()).Select(row => (row.PartnerId, row.StartsOn));
        var taken = requests.Select(row => (row.PartnerId, row.RequestedDate)).Concat(sessions).Concat(dates).ToHashSet();
        foreach (var partner in partners)
        {
            var free = Enumerable.Range(-300, 340).Where(day => day is < -10 or > 5).Select(today.AddDays).Where(day => !taken.Contains((partner.Id, day))).ToList();
            var chosen = free.Where(day => day < today).OrderBy(_ => random.Next()).Take(3).Concat(free.Where(day => day > today).OrderBy(_ => random.Next()).Take(1));
            db.PartnerClosedDays.AddRange(chosen.Select(day => new PartnerClosedDay { PartnerId = partner.Id, ClosedOn = day, Note = Pick(DemoWords.Closures) }));
        }
    }

    /// <summary>People look before they ask, so the views follow the suggestions and requests of the same week.</summary>
    private void Views()
    {
        var interest = rooms.SelectMany(room => room.Recommendations.Where(row => row.PartnerId != null).Select(row => (row.PartnerId!.Value, LocalDay(row.CreatedAt))))
            .Concat(requests.Where(row => row.Room.GatherType == "other").Select(row => (row.PartnerId, LocalDay(row.CreatedAt)))).GroupBy(row => row).ToDictionary(row => row.Key, row => row.Count());
        foreach (var partner in partners)
            for (var day = LocalDay(start); day <= today; day = day.AddDays(1))
            {
                var groups = Enumerable.Range(-1, 3).Sum(offset => interest.GetValueOrDefault((partner.Id, day.AddDays(offset))));
                var views = groups * random.Next(2, 6) + random.Next(0, day.DayOfWeek is DayOfWeek.Thursday or DayOfWeek.Friday ? 7 : 4);
                if (views == 0) continue;
                db.PartnerDailyStats.Add(new PartnerDailyStat { PartnerId = partner.Id, StatDate = day, ProfileViews = views, ListingOpens = (int)Math.Round(views * (.25 + random.NextDouble() * .5)) });
            }
    }
}
