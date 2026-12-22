using System.Text;

namespace MasterpieceMVC.Services.Matching;

public sealed record MapPoint(decimal Latitude, decimal Longitude);

public static class Geography
{
    public static MapPoint? Point(decimal? latitude, decimal? longitude) =>
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 &&
        (latitude != 0 || longitude != 0) ? new(latitude.Value, longitude.Value) : null;

    public static string AreaKey(string? area) => string.Join(' ',
        (area ?? "").Normalize(NormalizationForm.FormKC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    public static double Kilometres(MapPoint origin, MapPoint destination)
    {
        const double radians = Math.PI / 180;
        var lat = (double)(destination.Latitude - origin.Latitude) * radians;
        var lng = (double)(destination.Longitude - origin.Longitude) * radians;
        var haversine = Math.Pow(Math.Sin(lat / 2), 2) +
            Math.Cos((double)origin.Latitude * radians) * Math.Cos((double)destination.Latitude * radians) *
            Math.Pow(Math.Sin(lng / 2), 2);
        return 6371.0088 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(haversine, 0, 1)));
    }
}
