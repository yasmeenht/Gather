using System.Globalization;
using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Reads rooms for the signed-in user in the shape the room pages already use (wwwroot/rooms.json).</summary>
public class RoomQueryService(GatherDbContext db, IWebHostEnvironment env)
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
                r.StartDate, r.EndDate, r.CreatedAt, r.MeetingAt, r.MeetingLink,
                // The join code never leaves the database for anyone but the manager.
                r.RoomMembers.Any(m => m.UserId == userId && m.Role == "manager") ? r.JoinCode : null,
                r.RoomMembers
                    .Where(m => VisibleStatuses.Contains(m.Status))
                    .OrderBy(m => m.Id)
                    .Select(m => new MemberRow(m.Id, m.UserId, m.User != null ? m.User.FullName : null, m.Email, m.Role, m.Status))
                    .ToList()))
            .ToListAsync(cancellationToken);

        var notifications = await db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Take(10)
            .Select(n => new NotificationRow(n.Title, n.Detail, n.ActorId, n.Actor != null ? n.Actor.FullName : null, n.RoomId))
            .ToListAsync(cancellationToken);

        var people = new Dictionary<string, PersonDto> { [Me] = new(Me, myName, userId % 6) };
        string PersonKey(int id) => id == userId ? Me : "u" + id;

        var roomDtos = rooms.Select(room =>
        {
            var members = room.Members.Select(m =>
            {
                var person = m.UserId is int id
                    ? new PersonDto(PersonKey(id), id == userId ? myName : m.FullName ?? "", id % 6)
                    // Invited by email, no account yet: show the name part only, never the address.
                    : new PersonDto("e" + m.MemberId, (m.Email ?? "").Split('@')[0], m.MemberId % 6);
                people.TryAdd(person.Id, person);
                return new MemberDto(person.Id, person.Name, person.C,
                    Host: m.Role == "manager", Joined: m.Status == "joined", Prefs: false, Voted: false);
            }).ToList();

            var meet = room.MeetingAt is DateTime at && !string.IsNullOrEmpty(room.MeetingLink)
                ? new MeetDto(true, Day(DateOnly.FromDateTime(ToAmman(at))), ToAmman(at).ToString("h:mm tt", En), room.MeetingLink)
                : new MeetDto(false);

            return new RoomDto(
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
                Date: Day(room.StartDate),
                // Rooms store days only; the pages show "Time to be confirmed" for an empty time.
                Time: "",
                Members: members,
                Votes: new Dictionary<string, string>(),
                Winner: null,
                Meet: meet,
                JoinCode: room.JoinCode,
                AdminStatus: room.Moderation == "suspended" ? "Suspended" : null);
        }).ToList();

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
        DateTime CreatedAt, DateTime? MeetingAt, string? MeetingLink, string? JoinCode, List<MemberRow> Members);

    private sealed record MemberRow(int MemberId, int? UserId, string? FullName, string? Email, string Role, string Status);

    private sealed record NotificationRow(string Title, string? Detail, int? ActorId, string? ActorName, int? RoomId);
}
