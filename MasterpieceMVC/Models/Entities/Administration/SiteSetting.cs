namespace MasterpieceMVC.Models.Entities;

/// <summary>The single row behind the admin Settings page.</summary>
public class SiteSetting
{
    public byte SettingsId { get; set; }
    public string SiteName { get; set; } = "Gather";
    public string? ContactEmail { get; set; }
    public string? LogoUrl { get; set; }
    public string PrimaryColor { get; set; } = "#3347FF";
    public string SecondaryColor { get; set; } = "#FFE17A";
    public string? HeroTitle { get; set; }
    public string? HeroDescription { get; set; }
    public string? HeroImageUrl { get; set; }
    public string? SectionText { get; set; }
    public string? FeatureText { get; set; }
    /// <summary>JOD, one month of a partner subscription</summary>
    public decimal PartnerMonthlyPrice { get; set; } = 15m;
    /// <summary>JOD, twelve months</summary>
    public decimal PartnerYearlyPrice { get; set; } = 150m;
    public short MaxParticipants { get; set; } = 20;
    public bool MaintenanceMode { get; set; }
    public bool SignupsOpen { get; set; } = true;
    public bool RequireVerification { get; set; } = true;
    public bool GalleriesOn { get; set; } = true;
    public bool MeetingsOn { get; set; } = true;
    public bool ReviewNewPlaces { get; set; } = true;
    public bool PhotoReportingOn { get; set; } = true;
    public bool SealedVoting { get; set; } = true;
    public bool WeeklyDigest { get; set; }
    public int? UpdatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ApplicationUser? UpdatedByUser { get; set; }
}
