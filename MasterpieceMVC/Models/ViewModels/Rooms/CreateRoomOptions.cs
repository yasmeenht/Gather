using MasterpieceMVC.Services.Ai;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>The choices on the Create page, and how a described plan fills the form.</summary>
public static class CreateRoomOptions
{
    public static readonly string[] Cities = ["Amman", "Irbid", "Ajloun", "Jerash", "Aqaba", "Madaba", "Salt", "Wadi Musa (Petra)"];

    public static readonly (string Value, string Name)[] Covers =
    [
        ("#3347FF", "Cobalt blue"), ("#FF6A4D", "Coral"), ("#8CE7C0", "Mint"),
        ("#FFE17A", "Yellow"), ("#C9C2FF", "Lavender"), ("#0E1630", "Ink")
    ];

    /// <summary>Whether the card needs dark text on this colour (#RRGGBB).</summary>
    public static bool IsLight(string color)
    {
        int Part(int start) => Convert.ToInt32(color.Substring(start, 2), 16);
        return 0.299 * Part(1) + 0.587 * Part(3) + 0.114 * Part(5) > 130;
    }

    /// <summary>The two colours of a Gather's card, for a style attribute. Another colour is used when the saved one is not #RRGGBB.</summary>
    public static string CardStyle(string? color, string otherwise)
    {
        var isColor = color is { Length: 7 } && color[0] == '#' && color[1..].All(char.IsAsciiHexDigit);
        return isColor ? $"--card:{color};--on:{(IsLight(color!) ? "#0E1630" : "#fff")}" : $"--card:{otherwise};--on:#fff";
    }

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
        // What the person already typed stays.
        if (string.IsNullOrWhiteSpace(form.Name) && !string.IsNullOrEmpty(read.Name)) { form.Name = read.Name; filled.Add("name"); }
        if (string.IsNullOrWhiteSpace(form.Note) && !string.IsNullOrEmpty(read.Notes)) { form.Note = read.Notes; filled.Add("note"); }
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
