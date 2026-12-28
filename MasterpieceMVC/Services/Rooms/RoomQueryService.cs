using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Accounts;
using System.Globalization;
using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Room data projected for the signed-in viewer.</summary>
public class RoomQueryService(GatherDbContext db, IWebHostEnvironment env, VotingService voting, JitsiMeetings? jitsi = null)
{
    private const string Me = "me";

    public Task<byte?> YoungestAgeAsync(int roomId, CancellationToken token) =>
        db.Rooms.Where(row => row.Id == roomId).Select(row => row.YoungestAge).SingleOrDefaultAsync(token);
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;
    private static readonly string[] VisibleStatuses = ["joined", "invited"];
    private static DesignData? design;

    /// <summary>Rooms where the user is joined or invited, the people in them and the user's latest notifications.</summary>
    public async Task<RoomsPayloadDto> GetForUserAsync(int userId, string myName, CancellationToken cancellationToken = default)
    {
        if (!await AccountRoles.MayPlanAsync(db, userId, cancellationToken))
        {
            var designData = Design;
            var self = new Dictionary<string, PersonDto> { [Me] = new(Me, myName, userId % 6) };
            return new RoomsPayloadDto(self, designData.Types, designData.Stages, [], designData.Photos, Me);
        }

        // One SQL statement: rooms + room_members + users + cities, only the columns below.
        var rooms = await JoinedRooms(db.Rooms.AsNoTracking(), userId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new RoomRow(
                r.Id, r.Name, r.GatherType,
                r.City != null ? r.City.Name : null,
                r.Region, r.Area, r.Note, r.CoverColor, r.Stage, r.Moderation,
                r.StartDate, r.EndDate, r.CreatedAt, r.CompletedAt, r.MeetingAt, r.MeetingLink, r.RowVersion,
                // The join code never leaves the database for anyone but the manager.
                r.RoomMembers.Any(m => m.UserId == userId && m.Role == "manager") ? r.JoinCode : null,
                r.RoomMembers
                    .Where(m => VisibleStatuses.Contains(m.Status))
                    .OrderBy(m => m.Id)
                    .Select(m => new MemberRow(m.Id, m.UserId, m.User != null ? m.User.FullName : null, m.User != null ? m.User.AvatarUrl : null, m.Email, m.Role, m.Status, m.Rsvp,
                        m.Preference != null && m.Preference.SubmittedAt != null))
                    .ToList(),
                r.RoomMembers.Count(m => m.Role == "guest" && m.Status == "declined")))
            .ToListAsync(cancellationToken);

        // Shared summary for the combine page. Exact budgets and personal areas are private.
        // Nobody's own budget, days or text leaves the server.
        var roomIds = rooms.Select(r => r.Id).ToList();
        // Read participation for the latest round, even after the last ballot closes it.
        var rounds = await db.VoteRounds.AsNoTracking()
            .Where(r => roomIds.Contains(r.RoomId) && r.Status != "reset" &&
                !db.VoteRounds.Any(next => next.RoomId == r.RoomId && next.RoundNo > r.RoundNo))
            .Select(r => new
            {
                r.RoomId, r.RoundNo, r.Status,
                Revote = r.IsTieRevote ?? db.VoteRounds.Any(prev => prev.RoomId == r.RoomId &&
                    prev.RoundNo == r.RoundNo - 1 && prev.Status == "tied"),
                Voters = r.Votes.Where(v => v.VoteRound.VoteRoundOptions.Any(o => o.RecommendationId == v.RecommendationId))
                    .Select(v => v.MemberId).ToList()
            }).ToDictionaryAsync(r => r.RoomId, cancellationToken);

        var submitted = await db.Preferences
            .AsNoTracking()
            .Where(p => roomIds.Contains(p.Member.RoomId) && p.Member.Status == "joined" && p.SubmittedAt != null)
            .Select(p => new
            {
                p.Member.RoomId,
                Slots = p.PreferenceSlots.Select(s => new FreeSlot(s.AvailableOn, s.FromHour, s.ToHour)).ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        var byId = rooms.ToDictionary(r => r.Id);
        var groupByRoom = new Dictionary<int, GroupPreferenceDto>();
        foreach (var group in submitted.GroupBy(p => p.RoomId))
        {
            var room = byId[group.Key];
            var joined = room.Members.Count(m => m.Status == "joined");
            bool ready = group.Count() == joined;
            var windows = ready ? SharedAvailability.Intersect(
                group.Select(p => (IReadOnlyList<FreeSlot>)p.Slots).ToList()) : [];
            // Only publish the explicit room area, never a member’s preferred location.
            var area = string.IsNullOrWhiteSpace(room.Area) ? null : room.Area;
            var source = area != null ? "room" : !ready ? "waiting" : "unspecified";
            var diet = room.GatherType != "restaurant" ? "notApplicable" : ready ? "private" : "waiting";
            var availability = !ready ? "waiting" : windows.Count > 0 ? "shared" : "none";
            groupByRoom[group.Key] = new GroupPreferenceDto(null,
                new Dictionary<string, IReadOnlyList<string>>(), group.Count(), joined, diet, area, source, [], availability);
        }

        var jitsiAvailable = jitsi?.Ready == true && await db.SiteSettings.AnyAsync(
            setting => setting.SettingsId == 1 && setting.MeetingsOn, cancellationToken);
        var people = new Dictionary<string, PersonDto> { [Me] = new(Me, myName, userId % 6) };
        string PersonKey(int id) => id == userId ? Me : "u" + id;

        var finalRoomIds = rooms.Where(r => (r.Stage is "final" or "done") &&
            r.Members.Any(m => m.UserId == userId && m.Status == "joined")).Select(r => r.Id).ToList();
        var lockedPlans = await db.Recommendations.AsNoTracking()
            .Where(r => finalRoomIds.Contains(r.RoomId) && r.IsFinal)
            .Select(r => new { r.RoomId, r.Rank, r.PlannedDate, r.PlannedTime })
            .ToDictionaryAsync(r => r.RoomId, cancellationToken);
        var eventIds = rooms.Where(r => r.GatherType == "other" && r.Stage is "final" or "done")
            .Select(r => r.Id).ToList();
        // Only a confirmed brief becomes a reservation, and a cancelled one stays one. So this is the plan that was agreed, also after it was cancelled.
        Dictionary<int, EventPlanDto> eventPlans = eventIds.Count == 0 ? [] : await db.PartnerRequests.AsNoTracking()
            .Where(row => eventIds.Contains(row.RoomId) && row.Room.GatherType == "other" &&
                row.Intent == "reservation" && row.OfferVersion != null &&
                row.OfferTotal != null && row.OfferDate != null)
            .Select(row => new { row.RoomId, Plan = new EventPlanDto(row.Partner.Name, row.PartnerId,
                row.OfferDate!.Value, row.RequestedTime, row.OfferTotal, row.OfferItems.Where(item => item.Version == row.OfferVersion)
                    .OrderBy(item => item.Id).Select(item => new EventPlanLineDto(item.Label, item.Quantity, item.Note, item.LineTotal)).ToList(), row.Id, row.Status != RequestStatus.Confirmed) })
            .ToDictionaryAsync(row => row.RoomId, row => row.Plan, cancellationToken);
        var roomDtos = new List<RoomListItem>(rooms.Count);
        foreach (var room in rooms)
        {
            rounds.TryGetValue(room.Id, out var round);
            var voters = round?.Voters.ToHashSet() ?? [];
            var members = room.Members.Select(m =>
            {
                var person = m.UserId is int id
                    ? new PersonDto(PersonKey(id), m.FullName ?? (id == userId ? myName : ""), id % 6, m.Avatar)
                    // Invited by email, no account yet: show the name part only, never the address.
                    : new PersonDto("e" + m.MemberId, (m.Email ?? "").Split('@')[0], m.MemberId % 6);
                if (person.Id == Me) people[Me] = person;
                else people.TryAdd(person.Id, person);
                return new MemberDto(person.Id, person.Name, person.C,
                    Host: m.Role == "manager", Joined: m.Status == "joined", Prefs: m.Status == "joined" && m.Submitted, Voted: m.Status == "joined" && voters.Contains(m.MemberId), Guest: m.Role == "guest", Avatar: person.Avatar,
                    MembershipId: m.UserId != userId &&
                        room.Members.Any(manager => manager.UserId == userId && manager.Role == "manager")
                        ? m.MemberId : null);
            }).ToList();

            var meet = room.MeetingAt is DateTime at && !string.IsNullOrEmpty(room.MeetingLink)
                ? new MeetDto(true, Day(DateOnly.FromDateTime(ToAmman(at))), ToAmman(at).ToString("h:mm tt", En), JitsiMeetings.IsManaged(room.MeetingLink) ? null : room.MeetingLink,
                    ToAmman(at).ToString("yyyy-MM-dd", En), ToAmman(at).ToString("HH:mm", En))
                : new MeetDto(false);
            var managedMeeting = JitsiMeetings.IsManaged(room.MeetingLink);
            meet = meet with
            {
                Managed = managedMeeting,
                CanScheduleJitsi = jitsiAvailable && room.Moderation == "active" && room.Stage != "done",
                JitsiAvailability = !managedMeeting || room.MeetingAt is not DateTime start ? null
                    : room.Stage == "done" ? "ended"
                    : !jitsiAvailable || room.Moderation != "active" ? "unavailable"
                    : JitsiMeetings.JoinWindow(start, DateTime.UtcNow)
            };

            lockedPlans.TryGetValue(room.Id, out var plan);
            eventPlans.TryGetValue(room.Id, out var eventPlan);
            var me = room.Members.Single(row => row.UserId == userId);
            RoomVotingDto? summary = null;
            string? outcome = null;
            if (round != null)
            {
                bool manager = me.Role == "manager";
                bool hasVoted = voters.Contains(me.MemberId);
                if (room.Stage == "vote")
                {
                    outcome = round.Status switch
                    {
                        "open" => "open",
                        "decided" => "winner",
                        "tied" when !round.Revote => "revote",
                        "tied" => (await voting.GetAsync(room.Id, userId, cancellationToken))?.TieBreak switch
                        {
                            "match" => "winner",
                            "manager" => "managerPicks",
                            _ => null
                        },
                        _ => null
                    };
                }
                string action = (room.Stage, outcome) switch
                {
                    ("done", _) => "viewMemories",
                    ("final", _) => "viewPlan",
                    ("vote", "open") => hasVoted ? "viewVoting" : "vote",
                    ("vote", "winner") when manager => "lockPlan",
                    ("vote", "revote") when manager => "startRevote",
                    ("vote", "managerPicks") when manager => "chooseWinner",
                    _ => "viewResults"
                };
                summary = new RoomVotingDto(round.RoundNo, round.Status, round.Status is "tied" or "decided",
                    round.Revote, members.Count(m => m.Joined), members.Count(m => m.Voted), hasVoted, action);
            }
            var guests = room.Members.Where(row => row.Role == "guest").ToList();
            var rsvp = eventPlan is not null && me.Role == "manager"
                ? new EventRsvpCountsDto(guests.Count(row => row.Rsvp == "going"),
                    guests.Count(row => row.Rsvp == "not_going") + room.DeclinedGuests, guests.Count(row => row.Rsvp == null))
                : null;
            var decidedBy = eventPlan is not null ? "manager" : plan is null ? null :
                (await voting.GetAsync(room.Id, userId, cancellationToken))?.ManagerPicks == true ? "manager" : "vote";

            roomDtos.Add(new RoomDto(
                Id: room.Id.ToString(En),
                Name: room.Name,
                Type: room.GatherType,
                City: room.City ?? "",
                Region: room.Region,
                Area: room.Area ?? "",
                Note: room.GatherType == "other" && me.Role != "manager" ? "" : room.Note ?? "",   // an event note is written for organisers
                Cover: room.CoverColor,
                Stage: room.Stage,
                StartDate: room.StartDate,
                EndDate: room.EndDate,
                Created: ToAmman(room.CreatedAt).ToString("MMM d", En),
                Window: room.StartDate == room.EndDate ? Day(room.StartDate) : $"{Day(room.StartDate)} – {Day(room.EndDate)}",
                Date: Day(eventPlan?.Date ?? plan?.PlannedDate ?? room.StartDate),
                Time: (plan?.PlannedTime ?? eventPlan?.Time)?.ToString("h:mm tt", En) ?? "",
                Members: members,
                Votes: new Dictionary<string, string>(),
                Winner: plan is null ? null : (plan.Rank - 1).ToString(En),
                Meet: meet,
                JoinCode: room.JoinCode,
                AdminStatus: room.Moderation == "suspended" ? "Suspended" : null,
                Version: Convert.ToBase64String(room.RowVersion),
                Preferences: groupByRoom.TryGetValue(room.Id, out var group)
                    ? new Dictionary<string, GroupPreferenceDto> { ["group"] = group }
                    : null,
                DecidedBy: decidedBy,
                PlannedDate: eventPlan?.Date ?? plan?.PlannedDate,
                EventPlan: me.Role == "manager" ? eventPlan : eventPlan?.ForGuest(),
                MyRsvp: me.Role == "guest" ? me.Rsvp : null,
                RsvpCounts: rsvp,
                CompletedAt: me.Status == "joined" && room.CompletedAt is { } completed ? DateTime.SpecifyKind(completed, DateTimeKind.Utc) : null,
                Voting: summary,
                VoteOutcome: outcome));
        }

        // Only joined rooms contribute to People and to the private queries above.
        var pending = await PendingInvitations(db.Rooms.AsNoTracking(), userId, myName)
            .ToListAsync(cancellationToken);
        roomDtos.AddRange(pending);

        var data = Design;
        return new RoomsPayloadDto(JoinedPeople(roomDtos, people), data.Types, data.Stages, roomDtos, data.Photos, Me);
    }

    // Pending identities stay local to their invitation, even if a later caller adds them to people.
    public static Dictionary<string, PersonDto> JoinedPeople(IEnumerable<RoomListItem> rooms,
        IReadOnlyDictionary<string, PersonDto> people)
    {
        var ids = rooms.OfType<RoomDto>().SelectMany(r => r.Members).Select(m => m.Id).ToHashSet();
        ids.Add(Me);
        return people.Where(p => ids.Contains(p.Key)).ToDictionary();
    }

    public static IQueryable<Room> JoinedRooms(IQueryable<Room> rooms, int userId) =>
        rooms.Where(r => r.RoomMembers.Any(m => m.UserId == userId && m.Status == "joined"));

    internal static IQueryable<Room> PendingRooms(IQueryable<Room> rooms, int userId) =>
        rooms.Where(r => r.Moderation == "active" &&
            (r.GatherType == "other" || !r.Recommendations.Any()) &&
            (r.Stage == "setup" || r.Stage == "prefs" || r.Stage == "recs" ||
                (r.GatherType == "other" && r.Stage == "final")) &&
            r.RoomMembers.Any(m => m.UserId == userId && m.Status == "invited" &&
                (m.Email == null || (m.User != null && m.User.EmailConfirmed &&
                    m.User.Email != null && m.User.Email.ToLower() == m.Email.ToLower()))));

    public static IQueryable<PendingRoomDto> PendingInvitations(IQueryable<Room> rooms, int userId, string myName) =>
        PendingRooms(rooms, userId).OrderByDescending(r => r.CreatedAt)
            .Select(r => new PendingRoomDto(
                r.Id.ToString(), r.Name, r.GatherType, r.StartDate, r.EndDate,
                r.StartDate == r.EndDate ? Day(r.StartDate) : Day(r.StartDate) + " – " + Day(r.EndDate),
                r.Area ?? (r.City != null ? r.City.Name : ""),
                r.GatherType == "other" && r.Stage == "final",
                InvitationRoster(r.RoomMembers
                    .Where(m => m.Status == "joined" && m.UserId != null && m.User != null)
                    .OrderBy(m => m.Id)
                    .Select(m => new InvitationProfile(m.UserId!.Value, m.User!.FullName,
                        m.User.AvatarUrl, m.Role == "manager")).ToList(), userId, myName)));

    private sealed record InvitationProfile(int UserId, string Name, string? Avatar, bool Host);

    private static List<InvitationMemberDto> InvitationRoster(List<InvitationProfile> profiles, int userId, string myName)
    {
        var members = new List<InvitationMemberDto>();
        foreach (var profile in profiles)
        {
            // Never forward an arbitrary URL from a legacy profile.
            var avatar = profile.Avatar;
            var prefix = $"/media/avatars/{profile.UserId}?v=";
            if (avatar is null || !avatar.StartsWith(prefix, StringComparison.Ordinal) ||
                !long.TryParse(avatar.AsSpan(prefix.Length), NumberStyles.None, En, out var version) || version <= 0)
                avatar = null;

            var index = members.Count;
            members.Add(new InvitationMemberDto("p" + index, profile.Name, index % 6, profile.Host, true, avatar));
        }
        // The existing invitation UI identifies the viewer by this unjoined row.
        members.Add(new InvitationMemberDto(Me, myName, userId % 6, false, false, null));
        return members;
    }

    public async Task<RoomAccessDto?> FindForMemberAsync(int roomId, int userId, CancellationToken cancellationToken = default)
    {
        if (!await AccountRoles.MayPlanAsync(db, userId, cancellationToken)) return null;
        var room = db.Rooms.AsNoTracking().Where(r => r.Id == roomId);
        var joined = await JoinedRooms(room, userId)
            .Select(r => new RoomAccessDto(r.Id, r.Name, r.Stage,
                r.RoomMembers.Any(m => m.UserId == userId && m.Role == "manager"), "joined",
                r.RoomMembers.Any(m => m.UserId == userId && m.Role == "guest")))
            .FirstOrDefaultAsync(cancellationToken);
        if (joined is not null) return joined;

        return await PendingRooms(room, userId)
            .Select(r => new RoomAccessDto(r.Id, r.Name, "setup", false, "invited",
                r.GatherType == "other" && r.Stage == "final"))
            .FirstOrDefaultAsync(cancellationToken);
    }

    // Legacy empty recs rooms can still resolve invitations until a shortlist exists.
    public static IQueryable<JoinLinkDto> LinkPreviews(IQueryable<Room> rooms, int userId, string? email)
    {
        var links = rooms.Where(r => r.Moderation == "active" &&
            (r.GatherType == "other" || !r.Recommendations.Any()))
            .Select(r => new
            {
                r.Id, r.Name, r.GatherType, r.Stage,
                Status = r.RoomMembers.Where(m => m.UserId == userId ||
                        (email != null && m.UserId == null && m.Email == email))
                    .OrderByDescending(m => m.UserId == userId)
                    .Select(m => m.Status == "invited" && m.Email != null &&
                        (email == null || m.Email.ToLower() != email) ? "invalid" : m.Status)
                    .FirstOrDefault()
            });

        return links.Where(r => (r.Status == null || r.Status == "invited" || r.Status == "joined") &&
                (r.Stage == "setup" || r.Stage == "prefs" || (r.Stage == "recs" && r.Status == "invited") ||
                    (r.GatherType == "other" && r.Stage == "final")))
            .Select(r => new JoinLinkDto(r.Id.ToString(), r.Name, r.GatherType));
    }

    public async Task<JoinLinkDto?> GetInvitationPreviewAsync(string code, int userId, CancellationToken token)
    {
        code = code.Trim().ToUpperInvariant();
        if (code.Length == 0 || !await AccountRoles.MayPlanAsync(db, userId, token)) return null;

        var email = await db.Users.Where(u => u.Id == userId && u.EmailConfirmed)
            .Select(u => u.Email).SingleOrDefaultAsync(token);
        var matches = db.Rooms.AsNoTracking().Where(r => r.JoinCode == code);
        return await LinkPreviews(matches, userId, email?.Trim().ToLowerInvariant()).SingleOrDefaultAsync(token);
    }

    /// <summary>
    /// Only managers can look up contacts from other rooms.
    /// </summary>
    public async Task<IReadOnlyList<PersonDto>?> GetContactsAsync(int roomId, int userId, CancellationToken cancellationToken = default)
    {
        if (await FindForMemberAsync(roomId, userId) is not { MyStatus: "joined", IsManager: true }) return null;

        var contacts = await db.RoomMembers
            .AsNoTracking()
            .Where(m => m.RoomId != roomId
                     && m.Status == "joined"
                     && m.UserId != null && m.UserId != userId
                     && m.User!.Status == "active"
                     && !db.Partners.Any(partner => partner.OwnerId == m.UserId)
                     && m.Room.RoomMembers.Any(me => me.UserId == userId && me.Status == "joined"))
            .Select(m => new { Id = m.UserId!.Value, m.User!.FullName })
            .Distinct()
            .OrderBy(c => c.FullName)
            .ToListAsync(cancellationToken);

        return contacts.Select(c => new PersonDto("u" + c.Id.ToString(En), c.FullName, c.Id % 6)).ToList();
    }

    private static DateTime ToAmman(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Amman);

    private static string Day(DateOnly day) => day.ToString("ddd d MMM", En);

    /// <summary>types, stages and photos from wwwroot/design-data.json: design data, read once.</summary>
    private DesignData Design => design ??= DesignData.Load(Path.Combine(env.WebRootPath, "design-data.json"));

    private sealed record DesignData(JsonElement Types, JsonElement Stages, JsonElement Photos)
    {
        public static DesignData Load(string path)
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(path));
            var root = document.RootElement;
            return new DesignData(root.GetProperty("types").Clone(), root.GetProperty("stages").Clone(), root.GetProperty("photos").Clone());
        }
    }

    private sealed record RoomRow(
        int Id, string Name, string GatherType, string? City, string? Region, string? Area, string? Note,
        string CoverColor, string Stage, string Moderation, DateOnly StartDate, DateOnly EndDate,
        DateTime CreatedAt, DateTime? CompletedAt, DateTime? MeetingAt, string? MeetingLink, byte[] RowVersion, string? JoinCode, List<MemberRow> Members, int DeclinedGuests);

    private sealed record MemberRow(int MemberId, int? UserId, string? FullName, string? Avatar, string? Email, string Role, string Status, string? Rsvp, bool Submitted);

}
