using MasterpieceMVC.Controllers;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Ai;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class CoverageAndRecoveryTests
{
    [Fact]
    public async Task DestinationCeilingRejectsAmbiguousZeroAndAnythingAboveTheLowestBudget()
    {
        using var scenario = new PlanningScenario(places: 5);
        await scenario.SubmitAsync(Manager, Member, Third);
        var answer = await scenario.Db.Preferences.FirstAsync();
        answer.Budget = 10;
        var places = await scenario.Db.Places.OrderBy(p => p.Id).ToListAsync();
        places[0].PriceFrom = 0;
        places[1].PriceFrom = 0;
        places[1].PriceLabel = "Free entry";
        places[2].PriceFrom = 10;
        places[3].PriceFrom = 9;
        places[3].MandatoryFeePerPerson = 1.01m;
        places[4].PriceFrom = null;
        await scenario.Db.SaveChangesAsync();
        var set = await new CandidateService(scenario.Db).FindAsync(scenario.Room.Id);
        Assert.Equal(new[]{ places[1].Id, places[2].Id }, set!.Candidates.Select(c => c.PlaceId!.Value).Order());
    }

    [Fact]
    public void DistanceUsesRealPinsAndLeavesUnknownDistancesUnmeasured()
    {
        var start = Geography.Point(31m, 36m)!;
        var end = Geography.Point(32m, 36m)!;
        Assert.InRange(Geography.Kilometres(start, end), 111.19, 111.20);
        Assert.Null(Geography.Point(0, 0));
        Assert.Equal(Geography.AreaKey(" Jabal   Amman "), Geography.AreaKey("jabal amman"));
        var person = new MemberWants(25, [], [], Origin: start, RadiusKm: 100);
        var facts = new CandidateFacts("Amman", 5, Day, new(10, 0), 120, false, [], Location: end);
        var candidate = new Candidate(null, 1, null, "Outside", null, facts, "", null);
        Assert.Empty(CandidateService.WithinSelectedRadii([candidate], [person]));
        var unknown = candidate with { Facts = facts with { Location = null } };
        Assert.Null(Assert.Single(CandidateService.WithinSelectedRadii([unknown], [person])).StraightLineKm);
    }

    [Fact]
    public void ExistingOrganisersAreLimitedToHomeCityAndExplicitCoverageIsAuthoritative()
    {
        Assert.True(EventOfferService.Covers(1, null, 1));
        Assert.False(EventOfferService.Covers(1, null, 2));
        Assert.False(EventOfferService.Covers(1, "[2]", 1));
        Assert.True(EventOfferService.Covers(1, "[2]", 2));
        Assert.False(EventOfferService.Covers(1, "malformed", 1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SavingDetectsMeaningfulChangesToOptionsOutsideTheFirstThree(bool priceChanged)
    {
        PlanningScenario? current = null;
        var ranker = new CatalogueChange(async () =>
        {
            var places = current!.Db.Places;
            var last = await places.OrderByDescending(p => p.Id).FirstAsync();
            var row = places.Where(p => p.Id == last.Id);
            if (priceChanged) await row.ExecuteUpdateAsync(change => change.SetProperty(p => p.PriceFrom, 1m));
            else await row.ExecuteUpdateAsync(change => change.SetProperty(p => p.Description, "Updated catalogue copy"));
        });
        using var scenario = new PlanningScenario(places: 5, ranker: ranker);
        current = scenario;
        await scenario.SubmitAsync(Manager, Member, Third);
        var generated = await scenario.Recommendations.GenerateAsync(scenario.Room.Id, Manager, new(Generate: true));
        if (priceChanged)
        {
            Assert.Equal(RoomOutcome.Conflict, generated.Fail!.Outcome);
            Assert.Empty(await scenario.Db.Recommendations.ToListAsync());
        }
        else Assert.Equal(3, generated.Payload!.Items.Count);
    }

    private sealed class CatalogueChange(Func<Task> change) : IOptionRanker
    {
        public async Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
        {
            var result = await new RuleRanker().RankAsync(request, cancellationToken);
            await change();
            return result;
        }
    }

    [Fact]
    public async Task RecoveryReopensDecidedRoundWithEligibleOriginalOptionsOnly()
    {
        using var scenario = new PlanningScenario();
        await scenario.SubmitAsync(Manager, Member, Third);
        await scenario.Recommendations.GenerateAsync(scenario.Room.Id, Manager, new(Generate: true));
        Assert.Equal(RoomResult.Ok, await scenario.Voting.OpenAsync(scenario.Room.Id, Manager, "Manager"));
        var saved = await scenario.Db.Recommendations.OrderBy(r => r.Rank).ToListAsync();
        foreach (var voter in new[] { Manager, Member, Third })
            Assert.Equal(RoomResult.Ok, await scenario.Voting.CastAsync(scenario.Room.Id, voter, saved[0].Id));
        await scenario.Db.Places.Where(p => p.Id == saved[1].PlaceId)
            .ExecuteUpdateAsync(update => update.SetProperty(p => p.Status, "draft"));
        Assert.Equal(RoomOutcome.Conflict,
            (await scenario.Voting.ResetAsync(scenario.Room.Id, Manager, recoverUnavailable: true)).Outcome);
        Assert.Single(await scenario.Db.VoteRounds.AsNoTracking().ToListAsync());
        await scenario.Db.Places.Where(p => p.Id == saved[1].PlaceId)
            .ExecuteUpdateAsync(update => update.SetProperty(p => p.Status, "live"));
        await scenario.Db.Places.Where(p => p.Id == saved[0].PlaceId).ExecuteUpdateAsync(update => update.SetProperty(p => p.Status, "draft"));

        var view = await scenario.Recommendations.GetAsync(scenario.Room.Id, Member);
        Assert.False(view!.Items[0].Available);
        Assert.Equal(RoomOutcome.Conflict, (await scenario.Voting.CastAsync(scenario.Room.Id, Member, saved[0].Id)).Outcome);
        Assert.Equal(RoomOutcome.Forbidden, (await scenario.Voting.ResetAsync(scenario.Room.Id, Member, recoverUnavailable: true)).Outcome);
        Assert.Equal(RoomResult.Ok, await scenario.Voting.ResetAsync(scenario.Room.Id, Manager, recoverUnavailable: true));
        var rounds = await scenario.Db.VoteRounds.AsNoTracking().OrderBy(r => r.RoundNo).ToListAsync();
        Assert.Equal(new[] { "decided", "open" }, rounds.Select(round => round.Status));
        Assert.Equal(3, await scenario.Db.Votes.CountAsync());
        Assert.Equal(3, await scenario.Db.Recommendations.CountAsync());
        Assert.Equal(RoomOutcome.Conflict, (await scenario.Voting.CastAsync(scenario.Room.Id, Member, saved[1].Id, expectedRound: 1)).Outcome);
        Assert.Equal(2, await scenario.Db.VoteRoundOptions.CountAsync(option => option.VoteRoundId == rounds[1].Id));
    }

    [Fact]
    public async Task AvatarAudienceIsDirectionalForPendingInvitations()
    {
        using var scenario = new PlanningScenario(pending: true);
        Assert.True(await MediaController.CanViewAvatarAsync(scenario.Db, Manager, Manager));
        Assert.True(await MediaController.CanViewAvatarAsync(scenario.Db, Manager, Member));
        Assert.True(await MediaController.CanViewAvatarAsync(scenario.Db, Third, Manager));
        Assert.False(await MediaController.CanViewAvatarAsync(scenario.Db, Manager, Third));
        Assert.False(await MediaController.CanViewAvatarAsync(scenario.Db, 99, Manager));

        var invite = await scenario.Db.RoomMembers.SingleAsync(m => m.UserId == Third);
        invite.Status = "revoked";
        await scenario.Db.SaveChangesAsync();
        Assert.False(await MediaController.CanViewAvatarAsync(scenario.Db, Third, Manager));
    }

    [Fact]
    public async Task LegacyPhotoCopyIsVerifiedRepeatableAndKeepsSource()
    {
        using var scenario = new PlanningScenario();
        using var files = new PhotoFolders();
        var file = Guid.NewGuid().ToString("N") + ".png";
        var source = Path.Combine(files.Source, file);
        await File.WriteAllBytesAsync(source, [1, 2, 3, 4]);
        scenario.Db.Partners.Add(new Partner { Id = 41, OwnerId = Manager, PartnerType = "restaurant", Name = "Owner" });
        scenario.Db.GalleryPhotos.Add(new GalleryPhoto { Url = "/uploads/hub/" + file, PartnerId = 41 });
        await scenario.Db.SaveChangesAsync();
        var preview = Assert.Single(await LegacyHubPhotos.PrepareAsync(scenario.Db, files.Source, files.Target, false, default));
        Assert.Equal("ready", preview.Status);
        Assert.Equal(41, preview.PartnerId);
        Assert.Empty(Directory.GetFiles(files.Target));
        var copied = Assert.Single(await LegacyHubPhotos.PrepareAsync(scenario.Db, files.Source, files.Target, true, default));
        Assert.Equal("copied", copied.Status);
        Assert.Equal("alreadyCopied", Assert.Single(await LegacyHubPhotos.PrepareAsync(scenario.Db, files.Source, files.Target, true, default)).Status);
        Assert.True(File.Exists(source));
        scenario.Db.GalleryPhotos.Add(new GalleryPhoto { Url = "/uploads/hub/" + file, PartnerId = 42 });
        await scenario.Db.SaveChangesAsync();
        Assert.Equal("unverifiedOwner", Assert.Single(await LegacyHubPhotos.PrepareAsync(scenario.Db, files.Source, files.Target, true, default)).Status);
    }

    private sealed class PhotoFolders : IDisposable
    {
        private readonly string root = Directory.CreateTempSubdirectory("gather-legacy-photo-").FullName;
        public string Source => Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
        public string Target => Directory.CreateDirectory(Path.Combine(root, "private")).FullName;
        public void Dispose() => Directory.Delete(root, recursive: true);
    }

    [Theory]
    [InlineData(null, "Price unavailable")]
    [InlineData(0, "Free entry")]
    [InlineData(12, "From 12 JD per person")]
    public void PricesHaveDistinctLabels(int? price, string expected) =>
        Assert.Equal(expected, CataloguePrice.PerPerson(price, "From "));
}
