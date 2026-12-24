using System.Globalization;
using System.Text.RegularExpressions;

namespace MasterpieceMVC.Helpers;

/// <summary>A partner's place on Google Maps: a share link, or a pair of coordinates that becomes a Maps pin.</summary>
public static partial class MapLocation
{
    [GeneratedRegex(@"!3d(-?\d+(?:\.\d+)?)!4d(-?\d+(?:\.\d+)?)")] private static partial Regex Pin();
    [GeneratedRegex(@"^(-?\d+(?:\.\d+)?),\s*(-?\d+(?:\.\d+)?)$")] private static partial Regex Pair();

    public static string Search(string text) => "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(text);

    /// <summary>The Maps link for what the partner typed, or "" when it is not a Google Maps link or a pair of coordinates.</summary>
    public static string Link(string? value)
    {
        var text = (value ?? "").Trim();
        if (!text.StartsWith("https:") && Coordinates(text) is { } point)
            return Search(FormattableString.Invariant($"{point.Latitude},{point.Longitude}"));
        if (!Uri.TryCreate(text, UriKind.Absolute, out var link) || link.Scheme != Uri.UriSchemeHttps ||
            link.UserInfo.Length > 0 || !link.IsDefaultPort) return "";

        var isMaps = link.Host == "maps.google.com" ||
            link.Host is "google.com" or "www.google.com" && (link.AbsolutePath == "/maps" || link.AbsolutePath.StartsWith("/maps/"));
        var isShortLink = link.Host == "maps.app.goo.gl" || link.Host == "goo.gl" && link.AbsolutePath.StartsWith("/maps/");
        return isMaps || isShortLink ? link.AbsoluteUri : "";
    }

    public static (decimal Latitude, decimal Longitude)? Coordinates(string? value)
    {
        var text = (value ?? "").Trim();
        if (text.StartsWith("https:"))
        {
            if (!Uri.TryCreate(text, UriKind.Absolute, out var link)) return null;
            var pin = Pin().Match(link.AbsolutePath);
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(link.Query);
            text = pin.Success ? $"{pin.Groups[1]},{pin.Groups[2]}"
                : query.TryGetValue("query", out var search) && search.ToString().Length > 0 ? search.ToString()
                : query.TryGetValue("q", out var q) ? q.ToString() : "";
        }
        var pair = Pair().Match(text);
        if (!pair.Success ||
            !decimal.TryParse(pair.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude) ||
            !decimal.TryParse(pair.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude)) return null;
        return Math.Abs(latitude) <= 90 && Math.Abs(longitude) <= 180 ? (latitude, longitude) : null;
    }
}
