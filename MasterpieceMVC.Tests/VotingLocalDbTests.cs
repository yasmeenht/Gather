using System.Data.Common;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Rooms;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using static MasterpieceMVC.Tests.VotingLocalDbFixture;

namespace MasterpieceMVC.Tests;

[Collection(VotingLocalDbCollection.Name)]
public class VotingLocalDbTests(VotingLocalDbFixture database)
{
    [Fact]
    public async Task SameMemberCannotVoteTwiceInTheRound()
    {
        await using var db = database.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var room = await SeedRoomAsync(db);
        db.Votes.Add(room.Ballot(0, 0));
        await db.SaveChangesAsync();

        db.Votes.Add(room.Ballot(0, 1));
        await AssertRejectedAsync(() => db.SaveChangesAsync(), "UQ_votes_vote_round_id_member_id", 2601);
    }

    [Fact]
    public async Task RoundRejectsARecommendationOutsideItsOptions()
    {
        await using var db = database.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var room = await SeedRoomAsync(db, optionCount: 1);

        db.Votes.Add(room.Ballot(0, 1));
        await AssertRejectedAsync(() => db.SaveChangesAsync(), "FK_votes_vote_round_id_recommendation_id", 547);
    }

    [Fact]
    public async Task RoundRejectsAMemberFromAnotherRoom()
    {
        await using var db = database.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var room = await SeedRoomAsync(db);
        var otherRoom = await SeedRoomAsync(db);
        var vote = room.Ballot(0, 0);
        vote.MemberId = otherRoom.Members[0].Id;

        db.Votes.Add(vote);
        await AssertRejectedAsync(() => db.SaveChangesAsync(), "FK_votes_member_id_room_id", 547);
    }

    [Fact]
    public async Task RoomCannotHaveTwoOpenRounds()
    {
        await using var db = database.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var room = await SeedRoomAsync(db);

        db.VoteRounds.Add(new VoteRound { RoomId = room.Room.Id, RoundNo = 2 });
        await AssertRejectedAsync(() => db.SaveChangesAsync(), "UX_vote_rounds_one_open", 2601);
    }

    [Fact]
    public async Task RoomCannotHaveTwoFinalRecommendations()
    {
        await using var db = database.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var room = await SeedRoomAsync(db);
        MarkFinal(room.Recommendations[0], room);
        await db.SaveChangesAsync();

        MarkFinal(room.Recommendations[1], room);
        await AssertRejectedAsync(() => db.SaveChangesAsync(), "UX_recommendations_one_final", 2601);
    }

    [Fact]
    public async Task FinalRecommendationRequiresAPlannedDate()
    {
        await using var db = database.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var room = await SeedRoomAsync(db);
        var recommendation = room.Recommendations[0];
        MarkFinal(recommendation, room);
        recommendation.PlannedDate = null;

        await AssertRejectedAsync(() => db.SaveChangesAsync(), "CK_recommendations_final", 547);
    }

    [Fact]
    public async Task ClosedRoundShowsTotalsWithoutBallots()
    {
        await using var db = database.CreateContext();
        var room = await SeedRoomAsync(db);
        try
        {
            var voting = new VotingService(db);
            var roomId = room.Room.Id;
            var memberB = room.Users[1].Id;
            Assert.Equal(RoomOutcome.Ok, (await voting.CastAsync(roomId, room.Users[0].Id, room.Recommendations[0].Id)).Outcome);
            Assert.Equal(RoomOutcome.Ok, (await voting.CastAsync(roomId, memberB, room.Recommendations[1].Id)).Outcome);

            var sealedStatus = await voting.GetAsync(roomId, memberB);
            Assert.NotNull(sealedStatus);
            Assert.Equal("open", sealedStatus.Status);
            Assert.Equal(2, sealedStatus.Voted);
            Assert.Null(sealedStatus.Counts);
            Assert.Equal(new KeyValuePair<string, int>("me", 1), Assert.Single(sealedStatus.Votes));

            Assert.Equal(RoomOutcome.Ok, (await voting.CastAsync(roomId, room.Users[2].Id, room.Recommendations[0].Id)).Outcome);

            var revealed = await voting.GetAsync(roomId, memberB);
            Assert.NotNull(revealed);
            Assert.Equal("decided", revealed.Status);
            Assert.Equal(new[] { 2, 1 }, revealed.Counts);
            Assert.Empty(revealed.Votes);
            Assert.Null(revealed.Mine);
            Assert.Equal(3, revealed.VotedBy.Count);
        }
        finally
        {
            await database.DeleteRoomAsync(room);
        }
    }

    [Fact]
    public async Task LastTwoConcurrentVotesAreSavedAndCloseTheRoundOnce()
    {
        await using var db = database.CreateContext();
        var room = await SeedRoomAsync(db);
        try
        {
            var roomId = room.Room.Id;
            var firstOption = room.Recommendations[0].Id;
            var secondOption = room.Recommendations[1].Id;
            Assert.Equal(RoomOutcome.Ok,
                (await new VotingService(db).CastAsync(roomId, room.Users[0].Id, firstOption)).Outcome);

            var overlap = new ConcurrentVoteCommands();
            await using var firstContext = database.CreateContext(overlap);
            await using var secondContext = database.CreateContext(overlap);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            var results = await Task.WhenAll(
                new VotingService(firstContext).CastAsync(roomId, room.Users[1].Id, firstOption, timeout.Token),
                new VotingService(secondContext).CastAsync(roomId, room.Users[2].Id, secondOption, timeout.Token));

            Assert.All(results, result => Assert.Equal(RoomOutcome.Ok, result.Outcome));
            Assert.Equal(1, overlap.ClosingWrites);

            var round = Assert.Single(await db.VoteRounds.AsNoTracking()
                .Where(r => r.RoomId == roomId).ToListAsync());
            Assert.Equal("decided", round.Status);
            Assert.NotNull(round.ClosedAt);
            var saved = await db.Votes.AsNoTracking().Where(v => v.VoteRoundId == round.Id)
                .OrderBy(v => v.MemberId).Select(v => new { v.MemberId, v.RecommendationId }).ToListAsync();
            Assert.Equal(room.Members.Select(member => member.Id).Order(), saved.Select(v => v.MemberId));
            Assert.Contains(saved, vote => vote.MemberId == room.Members[1].Id && vote.RecommendationId == firstOption);
            Assert.Contains(saved, vote => vote.MemberId == room.Members[2].Id && vote.RecommendationId == secondOption);
        }
        finally
        {
            await database.DeleteRoomAsync(room);
        }
    }

    private static void MarkFinal(Recommendation recommendation, VotingRoom room)
    {
        recommendation.IsFinal = true;
        recommendation.PlannedDate = room.Room.StartDate;
        recommendation.PlannedTime = new TimeOnly(19, 0);
        recommendation.LockedBy = room.Users[0].Id;
        recommendation.LockedAt = DateTime.UtcNow;
    }

    private static async Task AssertRejectedAsync(Func<Task> write, string constraint, int errorNumber)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(write);
        var sql = Assert.IsType<SqlException>(error.InnerException);
        Assert.Contains(sql.Errors.Cast<SqlError>(), item =>
            item.Number == errorNumber && item.Message.Contains(constraint, StringComparison.Ordinal));
    }

    private sealed class ConcurrentVoteCommands : DbCommandInterceptor
    {
        private readonly TaskCompletionSource bothReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int requestsAtRoundLock;
        private int closingWrites;

        public int ClosingWrites => closingWrites;

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            // Hold the first request just before SQL so both transactions reach the round lock.
            if (command.CommandText.Contains("SELECT * FROM vote_rounds", StringComparison.OrdinalIgnoreCase))
            {
                if (Interlocked.Increment(ref requestsAtRoundLock) == 2) bothReady.TrySetResult();
                await bothReady.Task.WaitAsync(cancellationToken);
            }

            return result;
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("UPDATE [vote_rounds]", StringComparison.OrdinalIgnoreCase))
                Interlocked.Increment(ref closingWrites);
            return ValueTask.FromResult(result);
        }
    }
}
