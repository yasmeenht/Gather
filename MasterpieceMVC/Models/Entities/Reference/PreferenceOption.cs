namespace MasterpieceMVC.Models.Entities;

/// <summary>Every choice in the preference questions, grouped by kind of Gather and question.</summary>
public class PreferenceOption
{
    public int Id { get; set; }
    /// <summary>One of: restaurant, activity, tourism, other.</summary>
    public string GatherType { get; set; } = "";
    /// <summary>cuisine, mood, walk…</summary>
    public string Question { get; set; } = "";
    /// <summary>Whether the question takes several answers</summary>
    public bool AllowsMany { get; set; }
    public string Label { get; set; } = "";
    public short SortOrder { get; set; }

    public ICollection<OptionTag> OptionTags { get; set; } = [];
}
