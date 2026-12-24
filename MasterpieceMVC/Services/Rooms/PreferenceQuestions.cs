namespace MasterpieceMVC.Services.Rooms;

/// <summary>
/// How the preference questions look: title, order and the photo or icon of each answer.
/// Which questions and answers exist is decided by the preference_options table.
/// </summary>
public static class PreferenceQuestions
{
    /// <summary>Photos: true = big photo cards, false = buttons with an icon. Looks: answer → photo key or icon name.</summary>
    public record Question(string Key, string Title, bool Photos, params (string Answer, string Look)[] Looks)
    {
        // An answer that was added to the table later gets the look of the first one.
        public string LookOf(string answer) =>
            Looks.Where(look => look.Answer == answer).Select(look => look.Look).FirstOrDefault() ?? Looks[0].Look;
    }

    public static string Heading(string gatherType) => gatherType switch
    {
        "restaurant" => "What are you in the mood for?",
        "activity" => "What gets you moving?",
        _ => "What do you want to see?"
    };

    public static IReadOnlyList<Question> For(string gatherType) => gatherType switch
    {
        "restaurant" => Restaurant,
        "activity" => Activity,
        _ => Trip
    };

    private static readonly (string, string)[] InsideOrOutside = [("Indoor", "home"), ("Outdoor", "sun"), ("Either", "shuffle")];

    private static readonly Question[] Restaurant =
    [
        new("cuisine", "Cuisine", true, ("Levantine", "mezze"), ("Grill", "platter"), ("Vegetarian", "falafel"),
            ("Street food", "market1"), ("Café & dessert", "coffee2"), ("Anything", "friends1")),
        new("diet", "Dietary needs", false, ("Vegetarian options", "food"), ("Vegan", "heart"), ("Gluten-free", "tag"), ("Allergies", "bell")),
        new("mood", "Atmosphere", true, ("Quiet", "cafe"), ("Lively", "friends2"), ("Rooftop", "skyline"), ("Garden", "terrace")),
        new("env", "Indoor or outdoor", false, InsideOrOutside)
    ];

    private static readonly Question[] Activity =
    [
        new("act", "Activity interests", true, ("Sports & courts", "bowl1"), ("Outdoor & adventure", "hike1"),
            ("Games & challenges", "games1"), ("Creative & workshops", "museum3"), ("Water & swimming", "deadsea"),
            ("Music & entertainment", "friends2"), ("Open to anything", "friends2")),
        new("inout", "Indoor or outdoor", false, InsideOrOutside),
        new("level", "Intensity", false, ("Chill", "moon"), ("Moderate", "run"), ("Intense", "flag"))
    ];

    private static readonly Question[] Trip =
    [
        new("kind", "What draws you in", true, ("History", "ruins2"), ("Culture", "museum2"), ("Nature", "forest"), ("Food", "market1"),
            ("Adventure", "desert1"), ("Relaxation", "deadsea"), ("Landmarks", "castle"), ("Hidden gems", "mural")),
        new("len", "How long", false, ("Half day", "clock"), ("Full day", "sun"), ("Weekend", "moon")),
        new("walk", "Walking level", false, ("Easy", "heart"), ("Moderate", "run"), ("Hard", "mountain"))
    ];
}
