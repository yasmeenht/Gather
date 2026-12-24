using System.Globalization;

namespace MasterpieceMVC.Helpers;

/// <summary>The names and colours the admin pages share.</summary>
public static class AdminText
{
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");

    public static readonly (string Key, string Label)[] PartnerTypes =
        [("restaurant", "Restaurants"), ("activity", "Activities & places"), ("guide", "Tour guides"), ("events", "Event managers")];

    public static string PartnerType(string? key) => PartnerTypes.FirstOrDefault(type => type.Key == key).Label ?? "Partner";

    public static string RoomType(string type) => type switch
    {
        "restaurant" => "Restaurant / Food", "activity" => "Activity", "tourism" => "Tourism / Trip", _ => "Something else"
    };

    /// <summary>The colour of a partner, listing or subscription status.</summary>
    public static string StatusColor(string status) => status.ToLowerInvariant() switch
    {
        "approved" or "active" or "live" or "published" => "mint",
        "pending" => "but",
        "suspended" or "hidden" or "rejected" => "coral",
        _ => "lil"
    };

    /// <summary>The question behind an answer or a document of an application.</summary>
    public static string AnswerLabel(string key) => key switch
    {
        "cuisine" => "Food served", "dietary" => "Dietary options", "atmosphere" => "Atmosphere", "environment" => "Setting",
        "price" => "Price range", "category" => "Activity type", "groupSize" => "Biggest group", "intensity" => "Intensity",
        "languages" => "Languages", "eventTypes" => "Events they plan", _ => key
    };

    /// <summary>A saved UTC time as "24 Dec, 18:30" in Amman.</summary>
    public static string When(DateTime utc)
    {
        var time = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Amman);
        return time.ToString("d MMM, HH:mm", CultureInfo.InvariantCulture).Replace("Sep", "Sept");
    }
}
