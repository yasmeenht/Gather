namespace MasterpieceMVC.Models.Entities;

/// <summary>A day a member is free and the hours that work.</summary>
public class PreferenceSlot
{
    public int Id { get; set; }
    public int PreferenceId { get; set; }
    public DateOnly AvailableOn { get; set; }
    public byte FromHour { get; set; }
    public byte ToHour { get; set; }

    public Preference Preference { get; set; } = null!;
}
