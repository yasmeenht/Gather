using MasterpieceMVC.Services.Matching;
using Xunit.Abstractions;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>
/// The same invented groups and places, scored by version 1 and version 2. The numbers are in docs/scoring-comparison.md.
/// The random numbers are fixed, so every run gives the same result.
/// </summary>
public class ScoringComparisonTests(ITestOutputHelper output)
{
    [Fact]
    public void VersionTwoTreatsTheLeastSatisfiedMemberBetter()
    {
        const int groups = 600;
        var random = new Random(2026);
        int sameWinner = 0, better = 0, worse = 0;
        double lowOld = 0, lowNew = 0, averageOld = 0, averageNew = 0, spreadOld = 0, spreadNew = 0;
        for (var i = 0; i < groups; i++)
        {
            var type = new[] { "restaurant", "activity", "tourism" }[i % 3];
            var traits = WishCatalogue.All(type).ToArray();
            var budgets = Enumerable.Range(0, random.Next(2, 9)).Select(_ => random.Next(10, 50)).ToArray();
            var members = budgets.Select(budget =>
            {
                // Some members write one wish and some write many.
                var wants = random.GetItems(traits, random.Next(0, 9)).Distinct().ToArray();
                var avoids = random.GetItems(traits, random.Next(0, 3)).Distinct().Except(wants).ToArray();
                return new MemberWants(budget, wants.Where(t => t.Kind is not ("setting" or "walking")).Select(t => t.Name).ToArray(),
                    wants.Where(t => t.Kind == "setting").Select(t => t.Name).ToArray(), Wants: wants, Avoids: avoids, Matters: []);
            }).ToArray();
            var group = new GroupFacts(Day, Day, "Amman", budgets.Min(), budgets.Select(_ => (IReadOnlyList<FreeSlot>)[new FreeSlot(Day, 10, 22)]).ToList(), members, type == "tourism");
            var places = Enumerable.Range(1, 15).Select(id =>
            {
                var tags = random.GetItems(traits, random.Next(2, 8)).Select(t => t.Name).Distinct().ToArray();
                return new Candidate(id, null, null, $"Place {id:00}", null, new CandidateFacts("Amman", random.Next(0, budgets.Min() + 1), Day, new(12, 0), 120, tags.Contains("Outdoor"), tags), "x", null);
            }).ToArray();

            var old = OptionRanking.Rank(group, places, 1).Picks;
            var now = OptionRanking.Rank(group, places, 2).Picks;
            // One yardstick for both: how satisfied is each member with the first place.
            double[] Values(IReadOnlyList<RankedOption> picks) => GroupScorer.Members(group, picks[0].Candidate.Facts).Select(m => m.Value).ToArray();
            var (a, b) = (Values(old), Values(now));
            if (old[0].Candidate.PartnerId == now[0].Candidate.PartnerId) sameWinner++;
            if (b.Min() > a.Min() + 1e-9) better++; else if (b.Min() < a.Min() - 1e-9) worse++;
            (lowOld, lowNew, averageOld, averageNew) = (lowOld + a.Min(), lowNew + b.Min(), averageOld + a.Average(), averageNew + b.Average());
            double Spread(int version) { var scores = places.Select(p => version == 1 ? RuleScorer.Score(group, p.Facts).Score : GroupScorer.Score(group, p.Facts).Score).ToArray(); return scores.Max() - scores.Min(); }
            (spreadOld, spreadNew) = (spreadOld + Spread(1), spreadNew + Spread(2));
        }
        output.WriteLine($"groups={groups} same first place={sameWinner} lowest better={better} worse={worse}");
        output.WriteLine($"least satisfied member: old={lowOld / groups:P1} new={lowNew / groups:P1}");
        output.WriteLine($"average member: old={averageOld / groups:P1} new={averageNew / groups:P1}");
        output.WriteLine($"points between best and worst place: old={spreadOld / groups:F1} new={spreadNew / groups:F1}");
        Assert.True(lowNew > lowOld && averageNew > averageOld && better > worse && spreadNew > spreadOld);
    }
}
