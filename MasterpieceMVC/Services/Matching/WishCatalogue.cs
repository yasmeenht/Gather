namespace MasterpieceMVC.Services.Matching;

/// <summary>One attribute a place can state and a member can want or avoid. Name is unique inside its kind (table tags).</summary>
public readonly record struct Trait(string Kind, string Name);

/// <summary>
/// The only words Gather understands in a wish, for each kind of Gather. The AI may choose from this list and never
/// adds to it, and providers state the same words about their place. So both sides always speak the same language.
/// </summary>
public static class WishCatalogue
{
    public sealed record Group(string Title, string Kind, params string[] Names);

    /// <summary>Step-free access is a need, never a wish: it is asked separately and checked before scoring.</summary>
    public const string Access = "access", StepFree = "Step-free access", Stairs = "Has stairs";

    private static readonly Group Setting = new("Setting", "setting", "Indoor", "Outdoor");
    private static readonly string[] Calm = ["Quiet", "Lively"];

    private static readonly Group[] Restaurant =
    [
        new("Food", "cuisine", "Levantine", "Grill", "Italian", "Burgers", "Seafood", "Street food", "Café & dessert"),
        new("Atmosphere", "atmosphere", [.. Calm, "Rooftop", "Garden"]),
        new("Style", "style", "Casual", "Elegant", "Family friendly", "Live music", "Scenic view"),
        Setting
    ];

    private static readonly Group[] Activity =
    [
        new("Activity", "activity", "Padel", "Football", "Basketball", "Tennis", "Bowling", "Escape rooms", "Board games",
            "Workshops", "Hiking", "Cycling", "Climbing", "Water activities", "Music & entertainment"),
        new("Style", "style", "Competitive", "Teamwork", "Creative", "Learning", "Beginner friendly", "Family friendly"),
        new("Effort", "intensity", "Chill", "Moderate", "Intense"),
        new("Atmosphere", "atmosphere", Calm),
        Setting
    ];

    private static readonly Group[] Trip =
    [
        new("Themes", "theme", "History", "Culture", "Nature", "Food", "Adventure", "Relaxation", "Landmarks", "Hidden gems"),
        new("Walking", "walking", "Easy walk", "Moderate walk", "Hard walk"),
        new("Style", "style", "Family friendly", "Scenic view"),
        new("Atmosphere", "atmosphere", Calm),
        Setting
    ];

    public static IReadOnlyList<Group> For(string gatherType) => gatherType switch
    {
        "restaurant" => Restaurant,
        "activity" => Activity,
        "tourism" => Trip,
        _ => []
    };

    public static IEnumerable<Trait> All(string gatherType) =>
        For(gatherType).SelectMany(group => group.Names.Select(name => new Trait(group.Kind, name)));

    /// <summary>What an activity can say about itself: everything a member can wish for.</summary>
    public static readonly IReadOnlySet<string> ActivityKinds = Activity.Select(group => group.Kind).ToHashSet();

    /// <summary>
    /// The words of one activity. What the activity says about a group of words (its effort, for example) replaces what
    /// its business says in general; for the other groups the business speaks.
    /// </summary>
    public static List<string> ActivityWords(IEnumerable<string> business, IEnumerable<string> activity, string category)
    {
        var own = activity.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var replaced = Activity.Where(group => group.Names.Any(own.Contains)).SelectMany(group => group.Names).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // "Pottery · Workshops" are two words.
        return business.Where(word => !replaced.Contains(word)).Concat(own)
            .Concat(category.Split('·', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// The words of a guided tour. What the guide says about a group of words replaces what its places say. Without the guide's word the
    /// hardest walk counts, one place with stairs is enough for stairs, and only a tour without any other place is step-free.
    /// </summary>
    public static List<string> TourWords(IEnumerable<string> tour, IReadOnlyList<IReadOnlyList<string>> places)
    {
        var own = tour.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var words = new List<string>(own);
        foreach (var group in Trip.Where(group => !group.Names.Any(own.Contains)))
        {
            var said = group.Names.Where(name => places.Any(place => place.Contains(name, StringComparer.OrdinalIgnoreCase))).ToList();
            words.AddRange(group.Kind == "walking" ? said.TakeLast(1) : said);
        }
        if (!own.Contains(StepFree) && !own.Contains(Stairs))
        {
            if (places.Any(place => place.Contains(Stairs, StringComparer.OrdinalIgnoreCase))) words.Add(Stairs);
            else if (places.Count > 0 && places.All(place => place.Contains(StepFree, StringComparer.OrdinalIgnoreCase))) words.Add(StepFree);
        }
        return words;
    }

    /// <summary>What a guide can say about a tour.</summary>
    public static readonly IReadOnlySet<string> TourKinds = Trip.Select(group => group.Kind).ToHashSet();

    /// <summary>What a member can give extra weight in their own score. The keys are the scoring categories.</summary>
    public static readonly IReadOnlyList<(string Key, string Name)> Priorities =
        [("budget", "A low price"), ("city", "The area"), ("interests", "What we do there"), ("setting", "Indoor or outdoor")];

    public static bool IsPriority(string key) => Priorities.Any(priority => priority.Key == key);

    /// <summary>Kinds where a place is one thing: one match is enough. In the other kinds a member can want several things at once.</summary>
    public static bool OneIsEnough(string kind) => kind is "cuisine" or "activity" or "intensity" or "walking" or "length";
}
