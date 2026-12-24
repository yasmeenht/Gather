using MasterpieceMVC.Services.Ai;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>The choices on the Create page, and how a described plan fills the form.</summary>
public static class CreateRoomOptions
{
    public static readonly string[] Cities = ["Amman", "Irbid", "Ajloun", "Jerash", "Aqaba", "Madaba", "Salt", "Wadi Musa (Petra)"];

    /// <summary>The colour, its name, and whether the ticket needs dark text on it.</summary>
    public static readonly (string Value, string Name, bool Light)[] Covers =
    [
        ("#3347FF", "Cobalt blue", false), ("#FF6A4D", "Coral", false), ("#8CE7C0", "Mint", true),
        ("#FFE17A", "Yellow", true), ("#C9C2FF", "Lavender", true), ("#0E1630", "Ink", false)
    ];

    /// <summary>The occasion and its picture.</summary>
    public static readonly (string Name, string Photo)[] Occasions =
    [
        ("Birthday", "terrace"), ("Graduation", "friends2"), ("Wedding", "platter"), ("Engagement", "picnic"),
        ("Family gathering", "mezze"), ("Study session", "museum2"), ("Other celebration", "skyline")
    ];

    public static bool IsType(string? type) => type is "restaurant" or "activity" or "tourism" or "other";

    /// <summary>Puts what was read into the form and returns the message that says so.</summary>
    public static string Fill(CreateRoomViewModel form, PlanSentenceDto read)
    {
        var filled = new List<string>();
        if (!string.IsNullOrEmpty(read.Name)) { form.Name = read.Name; filled.Add("name"); }
        if (!string.IsNullOrEmpty(read.Notes)) { form.Note = read.Notes; filled.Add("note"); }
        // An event has its own steps, so the sentence never switches to it.
        if (read.GatherType is not null and not "other") { form.GatherType = read.GatherType; filled.Add("type"); }
        if (form.GatherType != "tourism" && Cities.Contains(read.City)) { form.City = read.City; filled.Add("city"); }
        if (read.StartDate is not null)
        {
            form.StartDate = read.StartDate;
            form.EndDate = read.EndDate ?? read.StartDate;
            filled.Add("dates");
        }

        var message = filled.Count > 0
            ? $"Filled: {string.Join(", ", filled)}. Check each step before you create."
            : "Nothing to fill from that sentence.";
        if (read.GatherType == "other") message += " It sounds like an event: choose Event in step 2.";
        if (read.BudgetHint > 0) message += $" Budget about {read.BudgetHint} JD: each member sets their own in preferences.";
        return message + (read.Source == "keywords" ? " (simple reading, no AI)" : " (read by AI)");
    }
}
