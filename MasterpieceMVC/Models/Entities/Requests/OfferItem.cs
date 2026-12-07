namespace MasterpieceMVC.Models.Entities;

public sealed class OfferItem
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public int Version { get; set; }
    public string Kind { get; set; } = "";
    public int SourceId { get; set; }
    public string Label { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public string Unit { get; set; } = "";
    public short Quantity { get; set; }
    public string? Note { get; set; }
    public decimal LineTotal { get; set; }
    public PartnerRequest Request { get; set; } = null!;
}
