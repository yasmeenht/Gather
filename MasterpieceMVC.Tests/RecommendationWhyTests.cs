using System.Text.Json;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>C06: "Why these 3" numbers come from the saved rows and add up; wish summary has counts, never names.</summary>
public class RecommendationWhyTests
{
    private static readonly GenerateRecommendationsRequest Generate = new(Generate: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FlexibleSuggestionsSurviveReloadWithoutWritingFinalPlanColumns(bool ai)
    {
        using var s = new PlanningScenario(ranker: ai ? new MovingRanker() : null);
        await s.SubmitAsync(Manager, Member, Third);
        // Mirror the non-final branch of CK_recommendations_final in the disposable database.
        await s.Db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER check_unlocked BEFORE INSERT ON recommendations
            WHEN NEW.is_final = 0 AND (NEW.planned_date IS NOT NULL OR NEW.planned_time IS NOT NULL
                OR NEW.locked_by IS NOT NULL OR NEW.locked_at IS NOT NULL)
            BEGIN SELECT RAISE(ABORT, 'CK_recommendations_final'); END;
            """);
        var result = await s.Recommendations.GenerateAsync(s.Room.Id, Manager, Generate);
        Assert.Null(result.Fail);
        s.Db.ChangeTracker.Clear();
        var saved = await s.Recommendations.GetAsync(s.Room.Id, Member);
        Assert.Equal(3, saved!.Items.Count);
        Assert.All(saved.Items, item => Assert.EndsWith("everyone is free", item.Hours));
        Assert.All(await s.Db.Recommendations.ToListAsync(), row =>
        {
            Assert.Null(row.PlannedDate);
            Assert.Null(row.PlannedTime);
        });
    }

    [Fact]
    public async Task RuleScoresAddUpPrivatelyAndAreNotProjected()
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member, Third);
        var wish = await s.Db.Preferences.FirstAsync(p => p.Member.UserId == Member);
        wish.WishFocus = """{"budget":"high","setting":"dont_care"}""";
        await s.Db.SaveChangesAsync();

        var payload = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, Generate)).Payload!;

        Assert.Equal(["Setting: doesn’t matter to 1 person"], payload.WishSummary);
        Assert.DoesNotContain(payload.WishSummary!, line => line.Contains("Member"));
        Assert.False(await s.Db.Recommendations.AnyAsync(r => r.IsFinal));            // a matched day is not a locked plan
        Assert.All(payload.Items, AssertNoScoreDisclosure);
        Assert.All(await s.Db.Recommendations.ToListAsync(), AssertSavedPoints);
    }

    [Fact]
    public async Task AiRankedOptionShowsMovedMaximaWithSafeReasonsOnly()
    {
        using var s = new PlanningScenario(ranker: new MovingRanker());
        await s.SubmitAsync(Manager, Member, Third);

        var payload = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, Generate)).Payload!;
        Assert.Equal("groq", payload.Items[0].RankedBy);
        Assert.All(payload.Items, AssertNoScoreDisclosure);
        var rows = await s.Db.Recommendations.ToListAsync();
        Assert.All(rows, AssertSavedPoints);
        using var original = JsonDocument.Parse(rows[0].RuleScores!);
        using var adjusted = JsonDocument.Parse(rows[0].Scores!);
        Assert.Equal(original.RootElement.GetProperty("max").GetProperty("dates").GetInt32() + 5,
            adjusted.RootElement.GetProperty("max").GetProperty("dates").GetInt32());
    }

    [Fact]
    public async Task ModelProseCannotReachStoredExplanationsOrResurfaceFromLegacyRankings()
    {
        using var s = new PlanningScenario(ranker: new MovingRanker());
        await s.SubmitAsync(Manager, Member, Third);
        var generated = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, Generate)).Payload!;
        Assert.All(generated.Items, item => Assert.DoesNotContain("Lina", string.Join(" ", item.Why)));
        foreach (var row in await s.Db.Recommendations.ToListAsync())
        {
            Assert.DoesNotContain("Lina", row.Reasons);
            Assert.DoesNotContain("Few places", row.Scores);
            row.RuleScores = null;
            row.Reasons = """["Lina wants a private dinner"]""";
        }
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        var legacy = await s.Recommendations.GetAsync(s.Room.Id, Member);
        Assert.All(legacy!.Items, AssertNoScoreDisclosure);
    }

    private static void AssertNoScoreDisclosure(RecommendationItemDto item)
    {
        Assert.Null(item.Match);
        Assert.Null(item.Explain);
        Assert.DoesNotContain(item.Why, reason => reason.Contains("Lina") || reason.Contains("neighbourhood") || reason.Contains("budget"));
        Assert.All(item.Why, reason => Assert.Contains("when saved", reason));
        Assert.Empty(item.Scores);
        Assert.Empty(item.Dist);
    }

    private static void AssertSavedPoints(Recommendation row)
    {
        using var data = JsonDocument.Parse(row.Scores!);
        var parts = data.RootElement.GetProperty("parts");
        Assert.Equal(5, parts.GetProperty("base").GetInt32());
        Assert.Equal(row.MatchScore, parts.EnumerateObject().Sum(part => part.Value.GetInt32()));
        Assert.Equal(95, data.RootElement.GetProperty("max").EnumerateObject().Sum(part => part.Value.GetInt32()));
    }

    // Use the same scoring path as accepted weights. Inject private prose to test that it is ignored.
    private sealed class MovingRanker : IOptionRanker
    {
        public Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var maxima = request.Maxima.ToDictionary(p => p.Key, p => p.Value);
            maxima["dates"] += 5;
            maxima["hours"] -= 5;
            var result = RuleRanker.Calculate(request, maxima, "groq");
            var picks = result.Ranking.Picks.Select(pick => pick with { Reasons = ["Lina wants a private dinner"] }).ToList();
            return Task.FromResult(result with { Ranking = result.Ranking with { Picks = picks } });
        }
    }
}
