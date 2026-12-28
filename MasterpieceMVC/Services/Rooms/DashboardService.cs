using System.Globalization;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Dashboard;
using MasterpieceMVC.Services.Memories;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Sorts a member's rooms into the four dashboard sections.</summary>
public class DashboardService(RoomQueryService rooms, AlbumService albums, DesignCatalog design)
{
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");
    private static readonly string[] Colors = ["#FFE17A", "#8CE7C0", "#C9C2FF", "#FFB8A6", "#A9D4FF", "#F7C6E8"];

    public async Task<DashboardViewModel> GetAsync(int userId, string name, CancellationToken token)
    {
        var all = (await rooms.GetForUserAsync(userId, name, token)).Rooms;
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Amman);

        // Each room goes into exactly one section, in this order: your turn, coming up, completed, in progress.
        var yourTurn = all.Where(room => RoomStatus.For(room).NeedsYou).ToList();
        var joined = all.Except(yourTurn).OfType<RoomDto>().ToList();
        var today = DateOnly.FromDateTime(now);
        var upcoming = UpcomingPlans(joined, today);
        var completed = joined.Where(room => room.Stage == "done")
            .OrderByDescending(room => room.PlannedDate ?? (room.Type == "other" ? room.StartDate : DateOnly.FromDateTime(ToAmman(room.CompletedAt)))).Take(DashboardViewModel.CompletedShown).ToList();
        var inProgress = joined.Where(room => !upcoming.Contains(room) && room.Stage != "done")
            .OrderBy(room => HasPassed(room, today)).ThenBy(room => room.Stage == "final" ? 0 : 1).ThenBy(room => room.PlannedDate ?? room.EndDate).ToList();

        return new DashboardViewModel
        {
            FirstName = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "",
            Initials = PageText.Initials(name),
            Weekday = now.DayOfWeek.ToString(),
            PartOfDay = now.Hour < 12 ? "morning" : now.Hour < 18 ? "afternoon" : "evening",
            HasRooms = all.Count > 0,
            YourTurn = yourTurn.Select(Card).ToList(),
            InProgress = inProgress.Select(Card).ToList(),
            Upcoming = upcoming.Select(room => Upcoming(room, today)).ToList(),
            Completed = await CompletedAsync(completed, userId, token)
        };
    }

    private RoomCardViewModel Card(RoomListItem item)
    {
        var room = item as RoomDto;
        var invitation = item as PendingRoomDto;
        // Only people who joined count; an invited person is not a member yet.
        var members = room is not null
            ? room.Members.Where(member => member.Joined).Select(member => Picture(member.Name, member.C)).ToList()
            : invitation!.Members.Where(member => member.Joined).Select(member => Picture(member.Name, member.C)).ToList();
        var hostedByYou = room is not null && room.Members.Any(member => member.Host && member.Id == "me");

        var parts = new List<string> { design.Type(item.Type).Short };
        var area = room?.Area ?? invitation?.Area;
        if (!string.IsNullOrEmpty(area)) parts.Add(area);
        parts.Add(members.Count == 1 ? "1 member" : $"{members.Count} members");
        if (hostedByYou) parts.Add("You host");

        return new RoomCardViewModel
        {
            Name = item.Name,
            Type = item.Type,
            Description = string.Join(" · ", parts),
            Status = RoomStatus.For(item),
            Members = members
        };
    }

    /// <summary>The soonest locked plan from today on.</summary>
    internal static RoomDto? NextPlan(IEnumerable<RoomDto> rooms, DateOnly today) => UpcomingPlans(rooms, today).FirstOrDefault();

    /// <summary>Every locked plan from today on, soonest first; plans without a date go last. A plan whose day has passed or that was cancelled is not coming up any more.</summary>
    private static List<RoomDto> UpcomingPlans(IEnumerable<RoomDto> rooms, DateOnly today) =>
        rooms.Where(room => room.Stage == "final" && room.EventPlan is not { Cancelled: true } && !HasPassed(room, today)).OrderBy(room => room.PlannedDate ?? DateOnly.MaxValue).ThenBy(room => TimeOnly.TryParse(room.Time, CultureInfo.InvariantCulture, out var clock) ? clock : TimeOnly.MaxValue).ToList();

    private static bool HasPassed(RoomDto room, DateOnly today) => room.Stage == "final" && (room.PlannedDate ?? room.EndDate) < today;

    private UpcomingPlanViewModel Upcoming(RoomDto room, DateOnly today)
    {
        var place = room.Area != "" ? room.Area : room.City;
        return new UpcomingPlanViewModel
        {
            Name = room.Name,
            Day = room.PlannedDate,
            Date = room.Date,
            When = room.PlannedDate is not { } day ? "" : (day.DayNumber - today.DayNumber) switch { 0 => "Today", 1 => "Tomorrow", < 7 and var left => $"In {left} days", _ => "" },
            Time = room.Time == "" ? "Time to be confirmed" : room.Time,
            Location = place == "" ? design.Type(room.Type).Short : $"{design.Type(room.Type).Short} · {place}",
            Link = PageLinks.FinalPlan(room.Id),
            Members = room.Members.Where(member => member.Joined).Select(member => Picture(member.Name, member.C)).ToList()
        };
    }

    private async Task<List<CompletedRoomViewModel>> CompletedAsync(List<RoomDto> completed, int userId, CancellationToken token)
    {
        if (completed.Count == 0) return [];
        var photoCounts = (await albums.ListAsync(userId, null, token)).ToDictionary(album => album.RoomId, album => album.Photos.Length);

        return completed.Select(room => new CompletedRoomViewModel
        {
            Name = room.Name,
            Date = PageText.LongDate(room.PlannedDate?.ToDateTime(TimeOnly.MinValue) ?? (room.Type == "other" ? room.StartDate.ToDateTime(TimeOnly.MinValue) : ToAmman(room.CompletedAt))),
            Image = room.Type switch
            {
                "activity" => "https://images.unsplash.com/photo-1545056453-f0359c3df6db?w=500",
                "tourism" => "https://images.unsplash.com/photo-1680423139832-49a9b706fb00?w=500",
                _ => "/assets/img/sunset.jpg"
            },
            Link = PageLinks.Gallery(room.Id),
            Photos = photoCounts.GetValueOrDefault(int.Parse(room.Id))
        }).ToList();
    }

    private static MemberPictureViewModel Picture(string name, int color) =>
        new(name, PageText.Initials(name), Colors[color % Colors.Length]);

    private static DateTime ToAmman(DateTime? utc) => TimeZoneInfo.ConvertTimeFromUtc(utc ?? DateTime.UtcNow, Amman);
}
