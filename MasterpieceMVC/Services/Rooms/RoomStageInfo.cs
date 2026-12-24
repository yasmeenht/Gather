namespace MasterpieceMVC.Services.Rooms;

/// <summary>The six steps of a room, in order, with the words the room page shows.</summary>
public record RoomStageInfo(string Key, string Label, string Text, int Progress)
{
    public static readonly RoomStageInfo[] All =
    [
        new("setup", "Room created", "Members invited", 8),
        new("prefs", "Preferences", "Everyone adds availability + wishes", 30),
        new("recs", "Top 3 matches", "Gather finds real places", 52),
        new("vote", "Voting", "The group decides", 72),
        new("final", "Final plan", "Date, time and place locked", 92),
        new("done", "Memories", "Saved to your archive", 100)
    ];
}
