namespace MasterpieceMVC.Models.Entities;

/// <summary>One vocabulary of facts (cuisine, setting, language, occasion…) shared by partners, places and matching.</summary>
public class Tag
{
    public int Id { get; set; }
    /// <summary>One of: cuisine, dietary, atmosphere, setting, activity, intensity, theme, language, occasion, expertise, detail.</summary>
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>1 for built-in choices, 0 for ones a partner added</summary>
    public bool IsSystem { get; set; }

    public ICollection<OptionTag> OptionTags { get; set; } = [];
}
