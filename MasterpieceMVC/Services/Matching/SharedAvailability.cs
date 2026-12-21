namespace MasterpieceMVC.Services.Matching;

// Preference slots are in local wall-clock hours. 24 is a valid end, never a start.
public record SharedWindow(DateOnly Date, int FromHour, int ToHour);

public static class SharedAvailability
{
    public static bool Covers(IReadOnlyList<IReadOnlyList<FreeSlot>> members, DateOnly date, TimeOnly start, int minutes)
    {
        if (minutes <= 0 || members.Count == 0) return false;
        var from = start.ToTimeSpan();
        var until = from.Add(TimeSpan.FromMinutes(minutes));
        return members.All(slots => slots.Any(slot => slot.Date == date &&
            from >= TimeSpan.FromHours(slot.FromHour) && until <= TimeSpan.FromHours(slot.ToHour)));
    }

    // There is one slot per member per date (unique database index).
    public static IReadOnlyList<SharedWindow> Intersect(IReadOnlyList<IReadOnlyList<FreeSlot>> members)
    {
        if (members.Count == 0) return [];
        var windows = new List<SharedWindow>();
        foreach (var day in members[0].Select(s => s.Date).Distinct().Order())
        {
            var slots = members.SelectMany(list => list.Where(s => s.Date == day)).ToList();
            if (slots.Count != members.Count) continue;
            int from = slots.Max(s => s.FromHour), to = slots.Min(s => s.ToHour);
            if (from < to) windows.Add(new SharedWindow(day, from, to));
        }
        return windows;
    }
}
