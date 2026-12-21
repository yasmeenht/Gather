using MasterpieceMVC.Models.Dtos.Rooms;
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
    public async Task RuleRankedOptionsExplainThemselvesAndAddUp()
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member, Third);
        var wish = await s.Db.Preferences.FirstAsync(p => p.Member.UserId == Member);
        wish.WishFocus = """{"budget":"high","setting":"dont_care"}""";
        await s.Db.SaveChangesAsync();

        var payload = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, Generate)).Payload!;

        Assert.Equal(["Budget: important to 1 person", "Setting: doesn’t matter to 1 person"], payload.WishSummary);
        Assert.DoesNotContain(payload.WishSummary!, line => line.Contains("Member"));
        Assert.False(await s.Db.Recommendations.AnyAsync(r => r.IsFinal));            // a matched day is not a locked plan
        foreach (var item in payload.Items)
        {
            var why = item.Explain!;
            Assert.Equal(6, why.Parts.Count);
            Assert.Equal(item.Match, 5 + why.Parts.Sum(p => p.Final));
            Assert.Equal(why.RuleTotal, item.Match);              // rules: rule and final are the same numbers
            Assert.Empty(why.Moved);
            if (item.SessionId is null) Assert.EndsWith("everyone is free", item.Hours);   // matched day, not the room window
            Assert.All(why.Parts, p => Assert.InRange(p.Final, 0, p.FinalMax));
        }
    }

    [Fact]
    public async Task AiRankedOptionShowsMovedMaximaWithSafeReasonsOnly()
    {
        using var s = new PlanningScenario(ranker: new MovingRanker());
        await s.SubmitAsync(Manager, Member, Third);

        var payload = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, Generate)).Payload!;
        var why = payload.Items[0].Explain!;

        Assert.Equal("groq", payload.Items[0].RankedBy);
        var moves = why.Moved.ToDictionary(m => m.Label);
        Assert.Equal(2, moves.Count);
        Assert.Equal("Given less weight in this ranking.", moves["Hours"].Reason);
        Assert.Equal("Given more weight in this ranking.", moves["Dates"].Reason);   // the private reason never reaches the page
        Assert.Equal(moves["Dates"].From + 5, moves["Dates"].To);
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
        Assert.All(legacy!.Items, item => Assert.Equal($"Match score: {item.Match} out of 100", Assert.Single(item.Why)));
    }

    // Stands in for a Groq answer that already passed the validator, except one stored reason that is private.
    private sealed class MovingRanker : IOptionRanker
    {
        public async Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
        {
            var rules = await new RuleRanker().RankAsync(request, cancellationToken);
            var maxima = request.Maxima.ToDictionary(p => p.Key, p => p.Value);
            maxima["dates"] += 5;
            maxima["hours"] -= 5;
            var picks = rules.Ranking.Picks.Select(pick =>
            {
                var parts = AiResponseValidator.Parts.ToDictionary(p => p, p => Math.Min(pick.Parts[p], maxima[p]));
                return pick with { Parts = parts, Total = 5 + parts.Values.Sum(), Reasons = ["Lina wants a private dinner"] };
            }).ToList();
            var reasons = new Dictionary<string, string> { ["dates"] = "Call Member 2 on +962 79 123 4567", ["hours"] = "Few places open late" };
            return new OptionRankingResult(new AiRanking(maxima, reasons, picks), "groq");
        }
    }
}
