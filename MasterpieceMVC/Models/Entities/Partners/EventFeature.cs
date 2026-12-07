namespace MasterpieceMVC.Models.Entities;

public class EventFeature
{
    public int Id { get; set; }
    public int PartnerId { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public string Unit { get; set; } = "";
    public bool IsHidden { get; set; }

    public Partner Partner { get; set; } = null!;
}