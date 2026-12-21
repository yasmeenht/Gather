namespace MasterpieceMVC.Tests;

// A label is a (category, importance) pair. Wrong importance loses the expected pair
// and adds an incorrect prediction. Omitted categories never earn points by themselves.
internal sealed class WishMetrics
{
    public int Total { get; private set; }
    public int Valid { get; private set; }
    public int Empty { get; private set; }
    public int Exact { get; private set; }
    public int Expected { get; private set; }
    public int Predicted { get; private set; }
    public int Correct { get; private set; }

    public void Add(IReadOnlyDictionary<string, string> expected, IReadOnlyDictionary<string, string>? actual)
    {
        Total++;
        Expected += expected.Count;
        if (actual == null) return;
        Valid++;
        if (actual.Count == 0) Empty++;
        Predicted += actual.Count;
        int correct = actual.Count(p => expected.GetValueOrDefault(p.Key) == p.Value);
        Correct += correct;
        if (correct == expected.Count && correct == actual.Count) Exact++;
    }

    private static string Ratio(int n, int d) => d == 0 ? "n/a" : $"{n}/{d} ({100.0 * n / d:F1}%)";

    public override string ToString() =>
        $"coverage={Ratio(Valid, Total)} empty={Empty} exact-valid={Ratio(Exact, Valid)} exact-all={Ratio(Exact, Total)} " +
        $"precision={Ratio(Correct, Predicted)} recall={Ratio(Correct, Expected)} F1={Ratio(2 * Correct, Expected + Predicted)}";
}
