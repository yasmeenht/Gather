using System.Globalization;
using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Reads rooms for the signed-in user in the shape the room pages already use (wwwroot/rooms.json).</summary>
public class RoomQueryService(GatherDbContext db, IWebHostEnvironment env, VotingService voting)
{
    private const string Me = "me";
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;
    private static readonly string[] VisibleStatuses = ["joined", "invited"];
    private static DesignData? design;

    /// <summary>Rooms where the user is joined or invited, the people in them and the user's latest notifications.</summary>
    public async Task<RoomsPayloadDto> GetForUserAsync(int userId, string myName, CancellationToken cancellationToken = default)
    {
        // One SQL statement: rooms + room_members + users + cities, only the columns below.
        var rooms = await db.Rooms
            .AsNoTracking()
            .Where(r => r.RoomMembers.Any(m => m.UserId == userId && VisibleStatuses.Contains(m.Status)))
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new RoomRow(
                r.Id, r.Name, r.GatherType,
                r.City != null ? r.City.Name : null,
                r.Region, r.Area, r.Note, r.CoverColor, r.Stage, r.Moderation,
                r.StartDate, r.EndDate, r.CreatedAt, r.MeetingAt, r.MeetingLink, r.RowVersion,
                // The join code never leaves the database for anyone but the manager.
                r.RoomMembers.Any(m => m.UserId == userId && m.Role == "manager") ? r.JoinCode : null,
                r.RoomMembers
                    .Where(m => VisibleStatuses.Contains(m.Status))
                    .OrderBy(m => m.Id)
                    .Select(m => new MemberRow(m.Id, m.UserId, m.User != null ? m.User.FullName : null, m.Email, m.Role, m.Status,
                        m.Preference != null && m.Preference.SubmittedAt != null,
                        // Who voted in the open round is public; what they chose is not.
                        m.Votes.Any(v => v.VoteRound.Status == "open")))
                    .ToList()))
            .ToListAsync(cancellationToken);

        // The group summary for the combine page: the lowest submitted budget and every chosen label.
        // Nobody's own budget, days or text leaves the server.
        var roomIds = rooms.Select(r => r.Id).ToList();
        var submitted = await db.Preferences
            .AsNoTracking()
            .Where(p => roomIds.Contains(p.Member.RoomId) && p.Member.Status == "joined" && p.SubmittedAt != null)
            .Select(p => new
            {
                p.Member.RoomId,
                p.Budget,
                Choices = p.PreferenceChoices.Select(c => new { c.Option.Question, c.Option.Label, c.Option.SortOrder }).ToList()
            })
            .ToListAsync(cancellationToken);
        var groupByRoom = submitted
            .GroupBy(p => p.RoomId)
            .ToDictionary(g => g.Key, g => new GroupPreferenceDto(
                g.Min(p => p.Budget),
                g.SelectMany(p => p.Choices)
                    .OrderBy(c => c.SortOrder)
                    .GroupBy(c => c.Question)
                    .ToDictionary(q => q.Key, q => (IReadOnlyList<string>)q.Select(c => c.Label).Distinct().ToList())));

        var notifications = await db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Take(10)
            .Select(n => new NotificationRow(n.Title, n.Detail, n.ActorId, n.Actor != null ? n.Actor.FullName : null, n.RoomId))
            .ToListAsync(cancellationToken);

        var people = new Dictionary<string, PersonDto> { [Me] = new(Me, myName, userId % 6) };
        string PersonKey(int id) => id == userId ? Me : "u" + id;

        var finalRoomIds = rooms.Where(r => (r.Stage is "final" or "done") &&
            r.Members.Any(m => m.UserId == userId && m.Status == "joined")).Select(r => r.Id).ToList();
        var lockedPlans = await db.Recommendations.AsNoTracking()
            .Where(r => finalRoomIds.Contains(r.RoomId) && r.IsFinal)
            .Select(r => new { r.RoomId, r.Rank, r.PlannedDate, r.PlannedTime })
            .ToDictionaryAsync(r => r.RoomId, cancellationToken);
        var roomDtos = new List<RoomDto>(rooms.Count);
        foreach (var room in rooms)
        {
            var members = room.Members.Select(m =>
            {
                var person = m.UserId is int id
                    ? new PersonDto(PersonKey(id), id == userId ? myName : m.FullName ?? "", id % 6)
                    // Invited by email, no account yet: show the name part only, never the address.
                    : new PersonDto("e" + m.MemberId, (m.Email ?? "").Split('@')[0], m.MemberId % 6);
                people.TryAdd(person.Id, person);
                return new MemberDto(person.Id, person.Name, person.C,
                    Host: m.Role == "manager", Joined: m.Status == "joined", Prefs: m.Status == "joined" && m.Submitted, Voted: m.Status == "joined" && m.Voted);
            }).ToList();

            var meet = room.MeetingAt is DateTime at && !string.IsNullOrEmpty(room.MeetingLink)
                ? new MeetDto(true, Day(DateOnly.FromDateTime(ToAmman(at))), ToAmman(at).ToString("h:mm tt", En), room.MeetingLink,
                    ToAmman(at).ToString("yyyy-MM-dd", En), ToAmman(at).ToString("HH:mm", En))
                : new MeetDto(false);

            lockedPlans.TryGetValue(room.Id, out var plan);
            var decidedBy = plan is null ? null :
                (await voting.GetAsync(room.Id, userId, cancellationToken))?.ManagerPicks == true ? "manager" : "vote";

            roomDtos.Add(new RoomDto(
                Id: room.Id.ToString(En),
                Name: room.Name,
                Type: room.GatherType,
                City: room.City ?? "",
                Region: room.Region,
                Area: room.Area ?? "",
                Note: room.Note ?? "",
                Cover: room.CoverColor,
                Stage: room.Stage,
                StartDate: room.StartDate,
                EndDate: room.EndDate,
                Created: ToAmman(room.CreatedAt).ToString("MMM d", En),
                Window: room.StartDate == room.EndDate ? Day(room.StartDate) : $"{Day(room.StartDate)} – {Day(room.EndDate)}",
                Date: Day(plan?.PlannedDate ?? room.StartDate),
                Time: plan?.PlannedTime?.ToString("h:mm tt", En) ?? "",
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
                PlannedDate: plan?.PlannedDate));
        }

        var notificationDtos = notifications.Select(n =>
        {
            string? personId = null;
            if (n.ActorId is int actorId)
            {
                personId = PersonKey(actorId);
                people.TryAdd(personId, new PersonDto(personId, actorId == userId ? myName : n.ActorName ?? "", actorId % 6));
            }
            return new NotificationDto(n.Title, n.Detail ?? "", personId, n.RoomId?.ToString(En));
        }).ToList();

        var data = Design;
        return new RoomsPayloadDto(people, data.Types, data.Stages, roomDtos, data.Photos, notificationDtos, Me);
    }

    // Exercise 5 (written by the project owner).

    public async Task<RoomAccessDto?> FindForMemberAsync(int roomId, int userId)
    {
        return await db.Rooms
            .AsNoTracking()
            // This room AND I have a joined/invited row in it — one check, one query.
            .Where(r => r.Id == roomId
                     && r.RoomMembers.Any(m => m.UserId == userId
                                            && VisibleStatuses.Contains(m.Status)))
            .Select(r => new RoomAccessDto(
                r.Id,
                r.Name,
                r.Stage,
                // IsManager: is my row the manager row?
                r.RoomMembers.Any(m => m.UserId == userId && m.Role == "manager"),
                // MyStatus: the status of my row ("joined" or "invited")
                r.RoomMembers.Where(m => m.UserId == userId)
                             .Select(m => m.Status)
                             .First()))
            .FirstOrDefaultAsync();
    }

    /// <summary>The join-link preview. Null when no room has this code.</summary>
    public async Task<InvitationPreviewDto?> GetInvitationPreviewAsync(string code, CancellationToken cancellationToken = default)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0) return null;

        var room = await db.Rooms
            .AsNoTracking()
            .Where(r => r.JoinCode == code)
            .Select(r => new
            {
                r.Id, r.Name, r.GatherType, r.StartDate, r.EndDate, r.Area, r.Moderation,
                City = r.City != null ? r.City.Name : null,
                Manager = r.RoomMembers.Where(m => m.Role == "manager").Select(m => m.User!.FullName).FirstOrDefault(),
                Members = r.RoomMembers
                    .Where(m => m.Status == "joined" && m.UserId != null)
                    .OrderBy(m => m.Id)
                    .Select(m => new { UserId = m.UserId!.Value, m.User!.FullName, Host = m.Role == "manager" })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (room is null) return null;

        // First names only; the colour comes from the id, but the id itself never leaves the server.
        var members = room.Members
            .Select(m => new PreviewMemberDto(FirstName(m.FullName), m.UserId % 6, m.Host))
            .ToList();

        return new InvitationPreviewDto(
            Id: room.Id.ToString(En),
            Name: room.Name,
            Type: room.GatherType,
            StartDate: room.StartDate,
            EndDate: room.EndDate,
            Window: room.StartDate == room.EndDate ? Day(room.StartDate) : $"{Day(room.StartDate)} – {Day(room.EndDate)}",
            Area: room.Area ?? room.City ?? "",
            ManagerName: room.Manager ?? "",
            MemberCount: members.Count,
            Members: members,
            AdminStatus: room.Moderation == "suspended" ? "Suspended" : null);
    }

    /// <summary>
    /// People the user can invite: joined members of the user's OTHER rooms (where the user is joined too).
    /// Null when the user is not a member of this room.
    /// </summary>
    public async Task<IReadOnlyList<PersonDto>?> GetContactsAsync(int roomId, int userId, CancellationToken cancellationToken = default)
    {
        if (await FindForMemberAsync(roomId, userId) is null) return null;

        var contacts = await db.RoomMembers
            .AsNoTracking()
            .Where(m => m.RoomId != roomId
                     && m.Status == "joined"
                     && m.UserId != null && m.UserId != userId
                     && m.User!.Status == "active"
                     && m.Room.RoomMembers.Any(me => me.UserId == userId && me.Status == "joined"))
            .Select(m => new { Id = m.UserId!.Value, m.User!.FullName })
            .Distinct()
            .OrderBy(c => c.FullName)
            .ToListAsync(cancellationToken);

        return contacts.Select(c => new PersonDto("u" + c.Id.ToString(En), c.FullName, c.Id % 6)).ToList();
    }

    private static string FirstName(string? fullName) =>
        (fullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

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
        DateTime CreatedAt, DateTime? MeetingAt, string? MeetingLink, byte[] RowVersion, string? JoinCode, List<MemberRow> Members);

    private sealed record MemberRow(int MemberId, int? UserId, string? FullName, string? Email, string Role, string Status, bool Submitted, bool Voted);

    private sealed record NotificationRow(string Title, string? Detail, int? ActorId, string? ActorName, int? RoomId);
}
