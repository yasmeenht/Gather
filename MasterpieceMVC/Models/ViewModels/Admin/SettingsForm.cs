using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Admin;

namespace MasterpieceMVC.Models.ViewModels.Admin;

/// <summary>The settings an administrator can change: the site rules and the two partner prices.</summary>
public sealed class SettingsForm
{
    /// <summary>The database stores this number for "no limit", so nobody may type it.</summary>
    public const int NoLimit = short.MaxValue;

    public bool Maintenance { get; set; }
    public bool Signups { get; set; }
    public int? MaxParticipants { get; set; }
    public bool Galleries { get; set; }
    public bool ReviewPlaces { get; set; }
    public bool PhotoReporting { get; set; }
    public bool Jitsi { get; set; }
    public bool Digest { get; set; }
    public decimal? PartnerMonthly { get; set; }
    public decimal? PartnerYearly { get; set; }

    public static SettingsForm From(SiteSettingsData saved, PartnerPricesViewModel prices) => new()
    {
        Maintenance = saved.Maintenance, Signups = saved.Signups, MaxParticipants = saved.MaxParticipants,
        Galleries = saved.Galleries, ReviewPlaces = saved.ReviewPlaces, PhotoReporting = saved.PhotoReporting,
        Jitsi = saved.Jitsi == true, Digest = saved.Digest == true,
        PartnerMonthly = prices.PartnerMonthly, PartnerYearly = prices.PartnerYearly
    };

    /// <summary>What is wrong with the answers, or null.</summary>
    public string? Problem() =>
        MaxParticipants is < 2 or >= NoLimit ? "Maximum people must be a whole number from 2, or empty for no limit"
        : PartnerMonthly is not > 0 || PartnerYearly is not > 0 ? "Partner prices must be more than 0" : null;

    /// <summary>The saved settings with the answers of this form.</summary>
    public SiteSettingsData Apply(SiteSettingsData saved) => saved with
    {
        Maintenance = Maintenance, Signups = Signups, MaxParticipants = (short?)MaxParticipants, Galleries = Galleries,
        ReviewPlaces = ReviewPlaces, PhotoReporting = PhotoReporting, Jitsi = Jitsi, Digest = Digest
    };
}

/// <summary>Saved is what is in the database now; Form is what the fields show.</summary>
public sealed record SettingsPage(SiteSettingsData Saved, SettingsForm Form);

/// <summary>One on/off row.</summary>
public sealed record SettingSwitch(string Name, bool On, string Label, string Text);
