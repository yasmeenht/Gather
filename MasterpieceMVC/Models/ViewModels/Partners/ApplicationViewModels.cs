using System.Text.Json;
using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Models.ViewModels.Partners;

/// <summary>The card a group would see: used by the landing page, the application and its status page.</summary>
public sealed record ListingCardViewModel(PartnerTypeInfo Type, string? Business, string? City, IReadOnlyList<string> Tags,
    string Badge = "★ Best match for your group");

/// <summary>The application form: all five steps, filled from an earlier application when it was not approved.</summary>
public sealed class ApplyViewModel
{
    public required PartnerTypeInfo Type { get; init; }
    public required PartnerApplicationForm Form { get; init; }
    public required IReadOnlyList<PartnerCityDto> Cities { get; init; }
    /// <summary>A visitor: the first step also makes or opens an account.</summary>
    public bool NeedsAccount { get; init; }
    /// <summary>The email of the account that applies, or null for a visitor.</summary>
    public string? SignedInAs { get; init; }
    /// <summary>False while administrators closed new sign-ups: a visitor can then only log in.</summary>
    public bool SignupsOpen { get; init; } = true;
    public IReadOnlyDictionary<string, PartnerProofDto> Proofs { get; init; } = new Dictionary<string, PartnerProofDto>();

    public IReadOnlyList<string> Answers(string question) => Form.Choices.GetValueOrDefault(question) ?? [];
    public string? City => Cities.FirstOrDefault(city => city.Id == Form.CityId)?.Name;
    public bool IsGuide => Type.Id == "guide";
    public ListingCardViewModel Card => new(Type, IsGuide ? Form.Business ?? Form.Owner : Form.Business, City,
        Type.Questions.SelectMany(question => Answers(question.Key)).ToList(), "★ New on Gather");
}

public sealed record ApplicationStatusViewModel(PartnerTypeInfo Type, PartnerApplicationDto Application)
{
    public ListingCardViewModel Card => new(Type, Application.Business, Application.City, ApplicationAnswers.All(Application.Details),
        "★ " + (Application.Status == "approved" ? "Approved partner" : "Preview"));
}

/// <summary>The answers are stored as JSON: { "cuisine": ["Grill"], "price": "$ · under 8 JD" }.</summary>
public static class ApplicationAnswers
{
    public static Dictionary<string, List<string>> Read(JsonElement answers) => answers.ValueKind != JsonValueKind.Object ? []
        : answers.EnumerateObject().ToDictionary(answer => answer.Name, answer => Values(answer.Value));

    public static List<string> All(JsonElement answers) => Read(answers).Values.SelectMany(values => values).ToList();

    public static string Write(PartnerTypeInfo type, Dictionary<string, List<string>> choices) =>
        JsonSerializer.Serialize(type.Questions.Where(question => choices.GetValueOrDefault(question.Key)?.Count > 0)
            .ToDictionary(question => question.Key, question => question.Multi ? (object)choices[question.Key] : choices[question.Key][0]),
            new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    private static List<string> Values(JsonElement value) => (value.ValueKind == JsonValueKind.Array
        ? value.EnumerateArray().Select(item => item.ToString()) : [value.ToString()]).Where(text => text.Length > 0).ToList();
}

/// <summary>One picture on a partner page: a photo, or a drawn scene (Scene) on two colours.</summary>
public sealed record PhotoTileViewModel(string? Url, string? Scene, string From, string To, string CssClass = "")
{
    public static PhotoTileViewModel For(string? url, string? scene, string? palette)
    {
        var (from, to) = Helpers.PageArt.Palette(palette);
        return new(url, scene, from, to);
    }
}

/// <summary>The Google Maps field. Form is the id of the form it belongs to when it stands outside that form.</summary>
public sealed record MapFieldViewModel(string Name, string? Value, string? Street, string? Area, string? City, string? Form = null, bool Required = false);
