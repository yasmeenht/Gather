namespace MasterpieceMVC.Helpers;

/// <summary>The icon and the colour of a notification: "good", "bad", "talk" or "plan".</summary>
public static class NotificationLook
{
    private static readonly string[] Bad = ["cancel", "declin", "expired", "not accepted", "hidden", "suspended", "withdr"];
    private static readonly string[] Good = ["confirmed", "approved", "accepted", "active", "restored", "completed"];

    public static (string Icon, string Tone) For(string kind, string title)
    {
        bool Says(string[] words) => words.Any(word => title.Contains(word, StringComparison.OrdinalIgnoreCase));
        if (Says(Bad)) return ("x", "bad");
        return kind switch
        {
            "room_invite" => ("mail", "talk"),
            "reply" => ("chat", "talk"),
            "vote_open" => ("vote", "plan"),
            "your_turn" => ("spark", "plan"),
            "plan_locked" => ("lock", "good"),
            "offer" => ("gift", "talk"),
            _ when Says(Good) => ("check", "good"),
            "request_status" => ("cal", "plan"),
            _ => ("bell", "plan")
        };
    }
}
