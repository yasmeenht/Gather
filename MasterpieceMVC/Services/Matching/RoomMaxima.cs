using System.Collections.ObjectModel;

namespace MasterpieceMVC.Services.Matching;

/// <summary>Combines saved wish labels into the six scoring maximums.</summary>
public static class RoomMaxima
{
    private const int Total = 95;
    private const int Minimum = 5;
    private const int Maximum = 35;
    private const double Influence = 10;
    private const double DontCare = 5;

    public static IReadOnlyDictionary<string, int> Defaults { get; } =
        new ReadOnlyDictionary<string, int>(new Dictionary<string, int>
        {
            ["dates"] = 20,
            ["hours"] = 20,
            ["budget"] = 15,
            ["city"] = 15,
            ["interests"] = 15,
            ["setting"] = 10
        });

    public static IReadOnlyDictionary<string, int> Calculate(IEnumerable<IReadOnlyDictionary<string, string>> members)
    {
        var weights = Defaults.ToDictionary(part => part.Key, part => (double)part.Value);
        foreach (var labels in members)
        {
            var known = labels.Where(label => Defaults.ContainsKey(label.Key)).ToList();
            var increases = known.Where(label => label.Value is "high" or "medium").ToList();
            var asked = increases.Sum(label => label.Value == "high" ? 10 : 5);
            var scale = asked > Influence ? Influence / asked : 1;
            foreach (var (part, label) in increases)
                weights[part] += (label == "high" ? 10 : 5) * scale;

            var decreases = known.Where(label => label.Value == "dont_care").ToList();
            var cut = decreases.Count == 0 ? 0 : Math.Min(DontCare, Influence / decreases.Count);
            foreach (var (part, _) in decreases)
                weights[part] -= cut;
        }

        return Normalize(weights);
    }

    // Same clamp, scale, rounding and stable remainder order as scoring-flow.html.
    private static IReadOnlyDictionary<string, int> Normalize(Dictionary<string, double> weights)
    {
        var locked = new HashSet<string>();
        for (var iteration = 0; iteration < 8; iteration++)
        {
            foreach (var part in Defaults.Keys)
            {
                var weight = weights[part];
                if (weight <= Minimum || weight >= Maximum)
                {
                    weights[part] = Math.Clamp(weight, Minimum, Maximum);
                    locked.Add(part);
                }
            }

            var lockedSum = locked.Sum(part => weights[part]);
            var free = Defaults.Keys.Where(part => !locked.Contains(part)).ToList();
            var freeSum = free.Sum(part => weights[part]);
            if (free.Count == 0 || Math.Abs(lockedSum + freeSum - Total) < 1e-9)
                break;

            var scale = (Total - lockedSum) / freeSum;
            foreach (var part in free)
                weights[part] *= scale;
        }

        var rounded = Defaults.Keys.ToDictionary(part => part,
            part => (int)Math.Floor(weights[part] + 0.5));
        var remainder = Total - rounded.Values.Sum();
        var order = Defaults.Keys.OrderByDescending(part => rounded[part]).ToArray();

        // A large room can clamp every part at once. Continue the same cycle until all points are assigned.
        for (var index = 0; remainder != 0; index = (index + 1) % order.Length)
        {
            var part = order[index];
            var change = Math.Sign(remainder);
            var next = rounded[part] + change;
            if (next is < Minimum or > Maximum)
                continue;
            rounded[part] = next;
            remainder -= change;
        }

        return new ReadOnlyDictionary<string, int>(rounded);
    }
}
