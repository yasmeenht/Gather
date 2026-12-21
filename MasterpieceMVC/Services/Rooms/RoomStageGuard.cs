namespace MasterpieceMVC.Services.Rooms;

/// <summary>
/// The only moves rooms.stage may make. Check CanMove before every stage change.
/// Everything else is refused: moving backwards, skipping ahead, and unknown stage names.
/// </summary>
public static class RoomStageGuard
{
    private static readonly HashSet<(string From, string To)> Allowed =
    [
        ("setup", "prefs"),   // the first preferences are saved
        ("setup", "recs"),    // matches found before anyone answered
        ("prefs", "recs"),    // matches found
        // Event offer acceptance checks gather_type = 'other' before using these moves.
        ("setup", "final"),
        ("prefs", "final"),
        ("recs", "recs"),     // legacy empty attempts only; saved rows cannot be replaced
        ("recs", "vote"),     // the manager opens voting
        ("vote", "final"),    // the plan is locked
        ("final", "done")     // the gather is marked complete
    ];

    public static bool CanMove(string from, string to) => Allowed.Contains((from, to));
}
