using MasterpieceMVC.Models.ViewModels.Shared;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>"Plan again": the few things the manager checks before the new Gather starts.</summary>
public class ReplanViewModel
{
    public int RoomId { get; set; }
    public string? Name { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public byte? YoungestAge { get; set; }

    // Only shown, never posted.
    public string GatherType { get; set; } = "";
    public int People { get; set; }
    public CancelledPlanViewModel? Cancelled { get; set; }
}

public sealed record ReplacedRoom(int Id, string Name);
