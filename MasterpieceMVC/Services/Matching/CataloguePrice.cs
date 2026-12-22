using System.Globalization;

namespace MasterpieceMVC.Services.Matching;

internal static class CataloguePrice
{
    // The old importer stored 0 for both free and unparseable prices. Require explicit evidence.
    public static bool IsExplicitlyFree(string? label) =>
        label?.Trim().TrimEnd('.') is { } text &&
        (text.Equals("free", StringComparison.OrdinalIgnoreCase) ||
         text.Equals("free entry", StringComparison.OrdinalIgnoreCase) ||
         text.Equals("free admission", StringComparison.OrdinalIgnoreCase) ||
         text.Equals("0 JD", StringComparison.OrdinalIgnoreCase));

    public static string PerPerson(decimal? value, string prefix = "") => value switch
    {
        null => "Price unavailable",
        0 => "Free entry",
        _ => prefix + value.Value.ToString("0.##", CultureInfo.InvariantCulture) + " JD per person"
    };
}
