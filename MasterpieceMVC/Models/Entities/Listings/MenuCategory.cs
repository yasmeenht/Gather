namespace MasterpieceMVC.Models.Entities;

/// <summary>Sections of a restaurant’s menu.</summary>
public class MenuCategory
{
    public int Id { get; set; }
    public int PartnerId { get; set; }
    public string Name { get; set; } = "";
    public short SortOrder { get; set; }

    public Partner Partner { get; set; } = null!;

    public ICollection<MenuItem> MenuItems { get; set; } = [];
}
