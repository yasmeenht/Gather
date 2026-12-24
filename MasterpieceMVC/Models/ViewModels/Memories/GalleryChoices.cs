namespace MasterpieceMVC.Models.ViewModels.Memories;

/// <summary>The looks a gallery can have. AlbumStyleInput accepts the same keys.</summary>
public static class GalleryChoices
{
    public record Theme(string Key, string Name, string Background, string Accent, string Texture, string Frame,
        bool Tape, bool Pins, bool Doodles, bool Extras);

    public static readonly Theme[] Themes =
    [
        new("scrapbook", "Scrapbook", "#F5EEDF", "#FF6A4D", "paper", "pola", true, false, true, true),
        new("sunny", "Sunny day", "#FFE17A", "#3347FF", "dots", "print", false, true, true, true),
        new("lilac", "Lilac hour", "#C9C2FF", "#FF6A4D", "grid", "pola", true, false, true, false),
        new("midnight", "Midnight", "#0E1630", "#FFE17A", "stars", "print", false, false, true, true),
        new("garden", "Mint garden", "#8CE7C0", "#0E1630", "lines", "pola", true, true, true, true),
        new("cobalt", "Cobalt", "#3347FF", "#FFE17A", "dots", "bare", false, false, true, false)
    ];

    public static readonly string[] Backgrounds =
        ["#F5EEDF", "#FFE17A", "#C9C2FF", "#8CE7C0", "#FFE3DC", "#EEF1F7", "#FFFFFF", "#3347FF", "#0E1630"];
    public static readonly string[] Accents = ["#FF6A4D", "#3347FF", "#FFE17A", "#8CE7C0", "#C9C2FF", "#0E1630", "#FFFFFF"];

    public static readonly (string Key, string Name)[] Layouts =
        [("scrap", "Scrapbook"), ("collage", "Collage"), ("polaroid", "Polaroids"), ("wall", "Photo wall")];
    public static readonly (string Key, string Name)[] Textures =
        [("paper", "Paper"), ("dots", "Dots"), ("grid", "Grid"), ("lines", "Notebook"), ("stars", "Stars"), ("none", "Plain")];
    public static readonly (string Key, string Name)[] Frames = [("pola", "Polaroid"), ("print", "Print"), ("bare", "Borderless")];
    public static readonly (string Key, string Name)[] Sizes = [("s", "Small"), ("m", "Medium"), ("l", "Large")];
    public static readonly (string Key, string Name)[] Looks =
        [("none", "Natural"), ("warm", "Warm"), ("fade", "Faded"), ("bw", "Black & white"), ("pop", "Pop")];

    /// <summary>White text on a dark colour, dark text on a light one.</summary>
    public static string TextOn(string color)
    {
        var rgb = Convert.ToInt32(color[1..], 16);
        var brightness = (rgb >> 16) * 0.299 + ((rgb >> 8) & 255) * 0.587 + (rgb & 255) * 0.114;
        return brightness < 140 ? "#fff" : "#0E1630";
    }
}
