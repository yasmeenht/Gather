namespace MasterpieceMVC.Models.Entities;

/// <summary>The working rules of one event organiser. Without a row the defaults below count.</summary>
public class EventSettings
{
    public int PartnerId { get; set; }
    /// <summary>How many events the organiser takes on one day.</summary>
    public byte EventsPerDay { get; set; } = 1;
    /// <summary>The smallest total a customer may send.</summary>
    public decimal? MinimumOrder { get; set; }
    /// <summary>How long the prices of a sent proposal hold.</summary>
    public byte OfferDays { get; set; } = 7;
    /// <summary>Copied into every proposal, so a later change does not touch what was agreed.</summary>
    public string? CancellationPolicy { get; set; }

    public Partner Partner { get; set; } = null!;
}
