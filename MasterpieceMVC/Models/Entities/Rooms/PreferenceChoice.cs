namespace MasterpieceMVC.Models.Entities;

/// <summary>The options a member tapped.</summary>
public class PreferenceChoice
{
    public int PreferenceId { get; set; }
    public int OptionId { get; set; }

    public Preference Preference { get; set; } = null!;
    public PreferenceOption Option { get; set; } = null!;
}
