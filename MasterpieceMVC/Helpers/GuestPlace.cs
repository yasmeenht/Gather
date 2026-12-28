using MasterpieceMVC.Models.Dtos.Rooms;

namespace MasterpieceMVC.Helpers;

/// <summary>Where an event is, in the words a guest reads.</summary>
public static class GuestPlace
{
    public static string Of(RoomDto room)
    {
        var text = string.Join(", ", new[] { room.Area, room.City }.Where(part => !string.IsNullOrWhiteSpace(part)).Distinct(StringComparer.OrdinalIgnoreCase));
        return text.Length == 0 ? "The host will tell you" : text;
    }

    /// <summary>Directions only help when there is more than a city.</summary>
    public static string? Map(RoomDto room) => string.IsNullOrWhiteSpace(room.Area) || string.Equals(room.Area, room.City, StringComparison.OrdinalIgnoreCase) ? null
        : "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(Of(room));
}
