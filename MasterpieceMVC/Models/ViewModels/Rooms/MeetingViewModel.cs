using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>The "Schedule a meeting" dialog. Date and time are in Amman.</summary>
public class MeetingViewModel : IValidatableObject
{
    public int RoomId { get; set; }

    [Required(ErrorMessage = "Choose a date and time.")]
    public DateOnly? Date { get; set; }

    [Required(ErrorMessage = "Choose a date and time.")]
    public TimeOnly? Time { get; set; }

    /// <summary>"external" for the group's own link, "jitsi" for a call made by Gather.</summary>
    public string Provider { get; set; } = "external";

    [StringLength(500, ErrorMessage = "That link is too long.")]
    public string? Link { get; set; }

    /// <summary>The room's version when the dialog opened, so two managers' changes are not mixed up.</summary>
    public string? Version { get; set; }

    public bool CanUseJitsi { get; set; }
    public bool Exists { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Provider == "jitsi") yield break;
        var valid = Uri.TryCreate(Link?.Trim(), UriKind.Absolute, out var link)
            && link.Scheme == Uri.UriSchemeHttps && link.Host != "meet.gather.app";
        if (!valid) yield return new ValidationResult("Enter a valid HTTPS link for your meeting.", [nameof(Link)]);
    }
}
