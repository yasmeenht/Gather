using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Rooms;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>What the group has so far, in words. Amounts, days and answers of one person are never shown.</summary>
public static class GroupText
{
    public static List<GroupFact> For(RoomDto room)
    {
        var group = room.Preferences?.GetValueOrDefault("group");
        return
        [
            new("Planning window", room.Window, "cal"),
            new("Times everyone is free", FreeTimes(group), "clock"),
            new("Budgets", Budgets(group), "wallet"),
            new("Area", Area(room), "pin"),
            new("Everyone’s choices", group?.Submitted > 0 ? "Used for the top 3 · answers stay private" : "Waiting for preferences", "heart")
        ];
    }

    private static string FreeTimes(GroupPreferenceDto? group)
    {
        if (group is null) return "Waiting for preferences";
        var waiting = group.Joined - group.Submitted;
        if (waiting > 0) return $"Waiting for {waiting} more {(waiting == 1 ? "answer" : "answers")}";
        return group.AvailabilityStatus == "shared" ? "There is a time everyone shares" : "No time works for everyone yet";
    }

    private static string Budgets(GroupPreferenceDto? group)
    {
        if (group is null) return "Waiting for preferences";
        return group.Submitted < group.Joined
            ? $"{group.Submitted} of {group.Joined} set · amounts stay private"
            : "Everyone’s limit is set · amounts stay private";
    }

    private static string Area(RoomDto room)
    {
        if (!string.IsNullOrEmpty(room.Area)) return room.Area;
        if (room.Type == "tourism") return string.IsNullOrEmpty(room.Region) ? "Anywhere in Jordan" : room.Region;
        return string.IsNullOrEmpty(room.City) ? "No area set" : "Anywhere in " + room.City;
    }
}
