namespace MasterpieceMVC.Helpers;

/// <summary>What a partner can choose instead of an uploaded photo: a drawn scene and its colours.</summary>
public static class PhotoChoices
{
    public static readonly string[] Scenes = ["sunset", "hills", "forest", "desert", "night", "ruins", "city", "table", "cafe", "bowl",
        "games", "water", "museum", "friends", "market", "picnic", "castle"];
    public static readonly string[] EventScenes = ["table", "friends", "city", "night"];
    public static readonly string[] Palettes = ["sunset", "ocean", "mint", "butter", "lilac", "ink"];

    public static string Label(string choice) => char.ToUpperInvariant(choice[0]) + choice[1..];
}

/// <summary>How people can visit an activity.</summary>
public static class VisitModes
{
    public static readonly (string Code, string Text)[] All =
        [("walk_in", "Walk in during opening hours"), ("ask_first", "Ask before visiting"), ("scheduled", "Scheduled times")];

    public static string Text(string code) => All.FirstOrDefault(mode => mode.Code == code).Text ?? All[1].Text;
}
