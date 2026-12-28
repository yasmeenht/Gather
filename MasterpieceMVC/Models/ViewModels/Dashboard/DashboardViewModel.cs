using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Models.ViewModels.Dashboard;

/// <summary>The member dashboard. Every room is in exactly one of the four sections.</summary>
public class DashboardViewModel
{
    public string FirstName { get; set; } = "";
    public string Initials { get; set; } = "";
    /// <summary>"morning", "afternoon" or "evening" in Amman.</summary>
    public string PartOfDay { get; set; } = "";
    public string Weekday { get; set; } = "";

    /// <summary>In progress starts with this many rooms; a button on the page shows the others. Rooms that wait for the member are never cut.</summary>
    public const int InProgressShown = 12, UpcomingShown = 4, CompletedShown = 3;

    public List<RoomCardViewModel> YourTurn { get; set; } = [];
    public List<UpcomingPlanViewModel> Upcoming { get; set; } = [];
    public List<CompletedRoomViewModel> Completed { get; set; } = [];
    public List<RoomCardViewModel> InProgress { get; set; } = [];

    public bool HasRooms { get; set; }
    /// <summary>"pending" or "rejected" when this member applied as a partner.</summary>
    public string? Application { get; set; }
}

public class RoomCardViewModel
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    /// <summary>"Restaurant / Food · Weibdeh · 4 members · You host"</summary>
    public string Description { get; set; } = "";
    public RoomStatus Status { get; set; } = null!;
    public List<MemberPictureViewModel> Members { get; set; } = [];
}

public class UpcomingPlanViewModel
{
    public string Name { get; set; } = "";
    public DateOnly? Day { get; set; }
    public string Date { get; set; } = "";
    /// <summary>"Today", "Tomorrow" or "In 3 days"; empty when it is further away.</summary>
    public string When { get; set; } = "";
    public string Time { get; set; } = "";
    public string Location { get; set; } = "";
    public string Link { get; set; } = "";
    public List<MemberPictureViewModel> Members { get; set; } = [];
}

public class CompletedRoomViewModel
{
    public string Name { get; set; } = "";
    public string Date { get; set; } = "";
    public string Image { get; set; } = "";
    public string Link { get; set; } = "";
    public int Photos { get; set; }
}

public record MemberPictureViewModel(string Name, string Initials, string Color);
