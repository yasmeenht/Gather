using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>The rooms list. Filter is "all", "need", "plan" or "final".</summary>
public class RoomsListViewModel
{
    public string Filter { get; set; } = "all";
    public bool HasRooms { get; set; }
    public List<RoomTileViewModel> Rooms { get; set; } = [];
}

public class RoomTileViewModel
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Area { get; set; } = "";
    public string Window { get; set; } = "";
    public GatherTypeInfo Type { get; set; } = null!;
    public PhotoViewModel Photo { get; set; } = null!;
    public RoomStatus Status { get; set; } = null!;
    /// <summary>How far the plan is, in percent. Null for an invitation.</summary>
    public int? Progress { get; set; }
    public List<AvatarViewModel> Members { get; set; } = [];
}
