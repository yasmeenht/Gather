namespace MasterpieceMVC.Models.Entities;

/// <summary>One attribute this member wants or wants to avoid. The member confirmed it before submitting.</summary>
public class PreferenceWish
{
    public int PreferenceId { get; set; }
    public int TagId { get; set; }
    /// <summary>true = wanted, false = to avoid</summary>
    public bool Wanted { get; set; }
    /// <summary>true = the AI read it in the member's text; false = the member picked it</summary>
    public bool FromText { get; set; }

    public Preference Preference { get; set; } = null!;
    public Tag Tag { get; set; } = null!;
}
