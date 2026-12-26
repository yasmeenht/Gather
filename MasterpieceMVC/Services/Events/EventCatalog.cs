namespace MasterpieceMVC.Services.Events;

public sealed record EventCategory(string Id, string Name, string Tone);

/// <summary>The kinds of services an organiser offers, how they are priced, and the one formula for a price.</summary>
public static class EventCatalog
{
    public const string Package = "package", Feature = "feature";
    public const decimal MaxTotal = 99_999_999.99m;
    public const int MaxLines = 60, MaxQuantity = 5000, MaxHours = 24;

    public static readonly EventCategory[] Categories =
    [
        new("furniture", "Tables and chairs", "but"), new("decoration", "Decorations", "lil"), new("flowers", "Flowers", "coral"),
        new("balloons", "Balloons", "lil"), new("lighting", "Lighting", "but"), new("sound", "Sound", "cob"),
        new("photography", "Photography", "mint"), new("catering", "Food and drinks", "coral"), new("entertainment", "Entertainment", "cob"),
        new("staff", "Staff", "mint"), new("delivery", "Delivery and setup", "but"), new("other", "Other services", "mint")
    ];

    public static readonly EventCategory PackageCategory = new(Package, "Ready-made packages", "cob");

    public static readonly (string Id, string Name, string Short)[] Units =
        [("per_item", "For each item", "each"), ("per_guest", "For each guest", "per guest"), ("per_event", "One fixed price", "fixed"), ("per_hour", "For each hour", "per hour")];

    public static EventCategory Category(string id) =>
        id == Package ? PackageCategory : Categories.FirstOrDefault(row => row.Id == id) ?? Categories[^1];

    public static bool IsUnit(string? id) => Units.Any(row => row.Id == id);
    public static string UnitText(string id) => Units.FirstOrDefault(row => row.Id == id).Short ?? "each";

    /// <summary>A fixed price is counted once, an hour price for the hours, and a guest price for all guests.</summary>
    public static int Limit(string unit) => unit switch { "per_event" => 1, "per_hour" => MaxHours, "per_guest" => 20, _ => MaxQuantity };

    public static decimal LineTotal(string unit, decimal price, int quantity, int guests) =>
        price * quantity * (unit == "per_guest" ? guests : 1);

    /// <summary>How many pieces of the organiser's stock a line takes. An hour or a fixed service takes one.</summary>
    public static int Pieces(string unit, int quantity, int guests) => unit switch
    {
        "per_guest" => quantity * guests,
        "per_item" => quantity,
        _ => 1
    };
}
