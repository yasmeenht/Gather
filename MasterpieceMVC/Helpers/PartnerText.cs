using System.Globalization;

namespace MasterpieceMVC.Helpers;

/// <summary>Prices, dates and times as the partner pages write them.</summary>
public static class PartnerText
{
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    /// <summary>"8.50 JD"</summary>
    public static string Jd(decimal amount) => amount.ToString("0.00", En) + " JD";

    /// <summary>"2026-12-24", the format of a date field.</summary>
    public static string Day(DateOnly? day) => day?.ToString("yyyy-MM-dd", En) ?? "";

    /// <summary>"19:00", the format of a time field.</summary>
    public static string Clock(TimeOnly? time) => time?.ToString("HH:mm", En) ?? "";
}

/// <summary>How full a session is, in words and as a chip colour.</summary>
public static class SessionFill
{
    public static string Text(Models.ViewModels.Partners.WorkspaceSession session) => session.Left == 0 ? "Full"
        : AlmostFull(session) ? $"Only {session.Left} left" : $"{session.Left} spots left";

    public static string Color(Models.ViewModels.Partners.WorkspaceSession session) =>
        session.Left == 0 ? "coral" : AlmostFull(session) ? "but" : "mint";

    private static bool AlmostFull(Models.ViewModels.Partners.WorkspaceSession session) =>
        session.Left <= Math.Max(1, session.Capacity / 5);
}
