namespace MasterpieceMVC.Helpers;

/// <summary>The conditions of an offer in words, the same for the partner and for guests.</summary>
public static class OfferTerms
{
    public static string Text(short? minGroup, byte days, TimeOnly? from, TimeOnly? to)
    {
        var parts = new List<string>();
        if (minGroup > 1) parts.Add($"Groups of {minGroup} or more");
        if ((days & Weekdays.All) != Weekdays.All) parts.Add(Weekdays.Text(days));
        if (from is { } start && to is { } end) parts.Add($"arriving {start:HH:mm} to {end:HH:mm}");
        return parts.Count == 0 ? "Every group, every day" : string.Join(" · ", parts);
    }
}
