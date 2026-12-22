using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Matching;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>
/// Sealed voting. Joined members only (everyone else gets NotFound); the member is always the signed-in
/// user's own room_members row. Only closed rounds show counts. Other members' choices stay private.
/// </summary>
public class VotingService(GatherDbContext db)
{
    private const string SuspendedMessage = "This room is suspended while an admin reviews it, so it can’t be changed right now.";
    private const string ChangedMessage = "Someone else changed this room. Reload and try again.";
    private const string ClosedMessage = "Voting has closed.";
    private const string NotVotingMessage = "This room isn’t voting right now.";

    private sealed record Access(int MemberId, bool IsManager, string Stage, string Moderation);
    private sealed record Joined(int MemberId, int? UserId);

    // ---------- reading ----------

    /// <summary>The latest round as the voting page reads it. Null when I'm not a joined member.</summary>
    public async Task<VotingStatusDto?> GetAsync(int roomId, int userId, CancellationToken cancellationToken = default)
    {
        var me = await AccessAsync(roomId, userId, cancellationToken);
        if (me is null) return null;

        var joined = await JoinedAsync(roomId, cancellationToken);
        var round = await db.VoteRounds.AsNoTracking()
            .Where(r => r.RoomId == roomId)
            .OrderByDescending(r => r.RoundNo)
            .Select(r => new { r.Id, r.RoundNo, r.Status })
            .FirstOrDefaultAsync(cancellationToken);

        if (round is null)
            return new VotingStatusDto(null, null, false, [], joined.Count, 0, [], null, false, null, [], false, null, false, null, null);

        // Indexes are rank - 1, the order vote.js uses.
        var recommendations = await db.Recommendations.AsNoTracking()
            .Where(r => r.RoomId == roomId)
            .Select(r => new { r.Id, r.Rank, r.MatchScore })
            .ToListAsync(cancellationToken);
        var indexOf = recommendations.ToDictionary(r => r.Id, r => r.Rank - 1);

        var options = await OptionsAsync(round.Id, cancellationToken);
        var allowed = options.Where(indexOf.ContainsKey).Select(id => indexOf[id]).Order().ToList();

        // Participation follows the current roster. Closed totals must never change when someone leaves:
        // comparing before and after would reveal their ballot.
        var joinedIds = joined.Select(m => m.MemberId).ToHashSet();
        var ballots = (await VotesAsync(round.Id, cancellationToken))
            .Where(v => options.Contains(v.RecommendationId) && indexOf.ContainsKey(v.RecommendationId))
            .ToList();
        var votes = ballots.Where(v => joinedIds.Contains(v.MemberId)).ToList();

        string Key(int memberId)
        {
            var member = joined.First(m => m.MemberId == memberId);
            return member.UserId == userId ? "me" : member.UserId is int id ? "u" + id : "e" + memberId;
        }

        var revote = await IsRevoteAsync(roomId, round.RoundNo, cancellationToken);
        var votedBy = votes.Select(v => Key(v.MemberId)).Order().ToList();
        var mine = votes.Where(v => v.MemberId == me.MemberId).Select(v => (int?)indexOf[v.RecommendationId]).FirstOrDefault();

        if (round.Status == "open")
        {
            // THE SEAL: who has voted and my own choice. No counts, no one else's choice.
            return new VotingStatusDto(round.RoundNo, "open", revote, allowed, joined.Count, votes.Count, votedBy, mine,
                false, null, [], false, null, false, null, null);
        }

        // Closed (decided or tied): aggregate results only.
        var tally = Tally(ballots, options);
        var counts = new int[recommendations.Count == 0 ? 0 : recommendations.Max(r => r.Rank)];
        foreach (var (id, count) in tally.Counts)
            if (indexOf.TryGetValue(id, out var index)) counts[index] = count;

        var top = tally.Leaders.Where(indexOf.ContainsKey).Select(id => indexOf[id]).Order().ToList();
        var tie = round.Status == "tied";
        int? winner = tally.WinnerId is int winnerId && indexOf.TryGetValue(winnerId, out var winnerIndex) ? winnerIndex : null;
        string? tieBreak = null;
        IReadOnlyList<int>? matchScores = null;
        var managerPicks = false;

        if (tie)
        {
            winner = null;
            if (revote)
            {
                // A tied revote: the highest match score wins; equal scores too, and the manager picks.
                var leaders = recommendations.Where(r => tally.Leaders.Contains(r.Id)).OrderBy(r => r.Rank).ToList();
                matchScores = leaders.Select(r => (int)r.MatchScore).ToList();
                var best = leaders.Max(r => r.MatchScore);
                var atBest = leaders.Where(r => r.MatchScore == best).ToList();
                if (atBest.Count == 1)
                {
                    tieBreak = "match";
                    winner = atBest[0].Rank - 1;
                }
                else
                {
                    tieBreak = "manager";
                    managerPicks = true;
                }
            }
        }

        return new VotingStatusDto(round.RoundNo, round.Status, revote, allowed, joined.Count, votes.Count, votedBy, null,
            true, counts, top, tie, winner, managerPicks, tieBreak, matchScores);
    }

    /// <summary>
    /// The winning recommendation id: the latest round's winner if decided; after a tied revote, the leader with the
    /// highest match_score; if leaders share that score, managerPick when it is one of them. Otherwise null.
    /// Reads only saved rows, so the answer is the same every time.
    /// </summary>
    public async Task<int?> FindWinnerAsync(int roomId, int? managerPick, CancellationToken cancellationToken = default)
    {
        var round = await db.VoteRounds.AsNoTracking()
            .Where(r => r.RoomId == roomId)
            .OrderByDescending(r => r.RoundNo)
            .Select(r => new { r.Id, r.RoundNo, r.Status })
            .FirstOrDefaultAsync(cancellationToken);
        if (round is null || round.Status is not ("decided" or "tied")) return null;

        var options = await OptionsAsync(round.Id, cancellationToken);
        var votes = await VotesAsync(round.Id, cancellationToken);
        var tally = Tally(votes, options);

        if (round.Status == "decided") return tally.WinnerId;
        if (!await IsRevoteAsync(roomId, round.RoundNo, cancellationToken)) return null;

        var leaderIds = tally.Leaders.ToList();
        var scores = await db.Recommendations.AsNoTracking()
            .Where(r => r.RoomId == roomId && leaderIds.Contains(r.Id))
            .Select(r => new { r.Id, r.MatchScore })
            .ToListAsync(cancellationToken);
        if (scores.Count == 0) return null;

        var best = scores.Max(r => r.MatchScore);
        var atBest = scores.Where(r => r.MatchScore == best).Select(r => r.Id).ToList();
        if (atBest.Count == 1) return atBest[0];
        return managerPick is int pick && atBest.Contains(pick) ? pick : null;
    }

    // ---------- actions ----------

    /// <summary>The manager opens round 1 with the saved top 3; every other joined member gets a vote_open notification.</summary>
    public async Task<RoomResult> OpenAsync(int roomId, int userId, string actorFirstName, CancellationToken cancellationToken = default)
    {
        var me = await AccessAsync(roomId, userId, cancellationToken);
        if (me is null) return RoomResult.NotFound;
        if (me.Moderation != "active") return RoomResult.Invalid(SuspendedMessage);
        if (!me.IsManager) return RoomResult.Forbidden("Only the room manager can open voting.");
        if (me.Stage == "vote") return RoomResult.Conflict("Voting is already open.");
        if (!RoomStageGuard.CanMove(me.Stage, "vote")) return RoomResult.Invalid("Voting opens once the top 3 are ready.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var room = (await db.Rooms.FromSql($"SELECT * FROM rooms WITH (UPDLOCK, ROWLOCK) WHERE id = {roomId}")
            .ToListAsync(cancellationToken)).SingleOrDefault();
        if (room is null) return RoomResult.NotFound;
        if (room.Moderation != "active") return RoomResult.Invalid(SuspendedMessage);
        if (!RoomStageGuard.CanMove(room.Stage, "vote")) return RoomResult.Conflict(ChangedMessage);

        if (await db.RoomMembers.AnyAsync(m => m.RoomId == roomId && m.Status == "invited", cancellationToken))
            return RoomResult.Invalid("Wait for invited members to accept or decline before opening voting.");

        var joined = await JoinedAsync(roomId, cancellationToken);
        var submitted = await db.RoomMembers.CountAsync(m => m.RoomId == roomId && m.Status == "joined" &&
            m.Preference != null && m.Preference.SubmittedAt != null, cancellationToken);
        if (joined.Count == 0 || submitted < joined.Count)
            return RoomResult.Invalid("Everyone needs to submit their preferences before voting opens.");

        var recommendationIds = await db.Recommendations
            .Where(r => r.RoomId == roomId).OrderBy(r => r.Rank).Select(r => r.Id)
            .ToListAsync(cancellationToken);
        if (recommendationIds.Count == 0)
            return RoomResult.Invalid("Find the top 3 before opening the vote.");

        if (await RecommendationService.NeedsRefreshAsync(db, roomId, cancellationToken))
            return RoomResult.Conflict("The saved shortlist predates the group’s answers. Voting cannot open.");

        var eligible = await new CandidateService(db).EligibleSavedIdsAsync(roomId, cancellationToken);
        recommendationIds.RemoveAll(id => !eligible.Contains(id));
        if (recommendationIds.Count == 0) return RoomResult.Conflict("None of the saved options is currently available.");

        try
        {
            var lastNo = await db.VoteRounds.Where(r => r.RoomId == roomId).MaxAsync(r => (int?)r.RoundNo, cancellationToken) ?? 0;
            db.VoteRounds.Add(NewRound(roomId, lastNo + 1, recommendationIds));
            room.Stage = "vote";

            foreach (var member in joined.Where(m => m.UserId is int id && id != userId))
            {
                db.Notifications.Add(new Notification
                {
                    UserId = member.UserId!.Value,
                    ActorId = userId,
                    Kind = "vote_open",
                    RoomId = roomId,
                    Title = $"{actorFirstName} opened voting",
                    Detail = room.Name
                });
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return RoomResult.Ok;
        }
        catch (DbUpdateConcurrencyException)
        {
            return RoomResult.Conflict(ChangedMessage);
        }
        catch (DbUpdateException e) when (Violates(e, "UX_vote_rounds_one_open") || Violates(e, "UQ_vote_rounds_room_id_round_no"))
        {
            return RoomResult.Conflict("Voting is already open.");
        }
    }

    /// <summary>
    /// My vote (insert, or change my row in this round). The last vote closes the round as decided or tied.
    /// The open round row is locked first, so two last votes can't both close it or both miss the close.
    /// </summary>
    public async Task<RoomResult> CastAsync(int roomId, int userId, int recommendationId, CancellationToken cancellationToken = default, int? expectedRound = null)
    {
        var me = await AccessAsync(roomId, userId, cancellationToken);
        if (me is null) return RoomResult.NotFound;
        if (me.Moderation != "active") return RoomResult.Invalid(SuspendedMessage);
        if (me.Stage != "vote") return RoomResult.Invalid(NotVotingMessage);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // 1. Lock the open round row (held until commit). Always the round before the votes: one lock order.
            var round = (await db.VoteRounds
                .FromSql($"SELECT * FROM vote_rounds WITH (UPDLOCK, ROWLOCK) WHERE room_id = {roomId} AND status = 'open'")
                .ToListAsync(cancellationToken))
                .SingleOrDefault();
            if (round is null) return RoomResult.Conflict(ClosedMessage);
            if (expectedRound.HasValue && expectedRound != round.RoundNo)
                return RoomResult.Conflict("The round changed. Reload before voting.");

            var options = await OptionsAsync(round.Id, cancellationToken);
            if (!options.Contains(recommendationId)) return RoomResult.Invalid("That option isn’t part of this vote.");

            if (!(await new CandidateService(db).EligibleSavedIdsAsync(roomId, cancellationToken)).Contains(recommendationId))
                return RoomResult.Conflict("That option is no longer available.");

            // 2. My vote: one row per member per round.
            var vote = await db.Votes.FirstOrDefaultAsync(v => v.VoteRoundId == round.Id && v.MemberId == me.MemberId, cancellationToken);
            if (vote is null)
                db.Votes.Add(new Vote { VoteRoundId = round.Id, MemberId = me.MemberId, RecommendationId = recommendationId, RoomId = roomId });
            else
            {
                vote.RecommendationId = recommendationId;
                vote.CastAt = DateTime.UtcNow;
            }
            await db.SaveChangesAsync(cancellationToken);

            // 3. Count. Complete → close the round as decided or tied.
            var joinedIds = (await JoinedAsync(roomId, cancellationToken)).Select(m => m.MemberId).ToList();
            var result = VoteTally.Count(await VotesAsync(round.Id, cancellationToken), joinedIds, options);
            if (result.Outcome != TallyOutcome.Incomplete)
            {
                round.Status = result.Outcome == TallyOutcome.Winner ? "decided" : "tied";
                round.ClosedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return RoomResult.Ok;
        }
        catch (DbUpdateException e) when (Violates(e, "UQ_votes_vote_round_id_member_id"))
        {
            return RoomResult.Conflict("Your vote was already saved. Reload to see it.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return RoomResult.Conflict(ChangedMessage);
        }
    }

    /// <summary>The manager opens a revote between the tied leaders. A revote can't be revoted: match score breaks that tie.</summary>
    public async Task<RoomResult> RevoteAsync(int roomId, int userId, CancellationToken cancellationToken = default)
    {
        var me = await AccessAsync(roomId, userId, cancellationToken);
        if (me is null) return RoomResult.NotFound;
        if (me.Moderation != "active") return RoomResult.Invalid(SuspendedMessage);
        if (!me.IsManager) return RoomResult.Forbidden("Only the room manager can start a revote.");
        if (me.Stage != "vote") return RoomResult.Invalid(NotVotingMessage);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var latest = await LockLatestRoundAsync(roomId, cancellationToken);
            if (latest is null || latest.Status != "tied") return RoomResult.Invalid("There is no tie to revote.");
            if (await IsRevoteAsync(roomId, latest.RoundNo, cancellationToken))
                return RoomResult.Invalid("This was already a revote. The higher match score breaks this tie.");

            if (latest.RoundNo == byte.MaxValue) return RoomResult.Conflict("The room reached its voting round limit.");
            var votes = await VotesAsync(latest.Id, cancellationToken);
            var leaders = Tally(votes, await OptionsAsync(latest.Id, cancellationToken)).Leaders;
            if (leaders.Count < 2) return RoomResult.Invalid("There is no tie to revote.");

            var eligible = await new CandidateService(db).EligibleSavedIdsAsync(roomId, cancellationToken);
            if (leaders.Any(id => !eligible.Contains(id)))
                return RoomResult.Conflict("A finalist is unavailable. Start availability recovery instead.");
            db.VoteRounds.Add(NewRound(roomId, latest.RoundNo + 1, leaders, isTieRevote: true));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return RoomResult.Ok;
        }
        catch (DbUpdateException e) when (Violates(e, "UX_vote_rounds_one_open") || Violates(e, "UQ_vote_rounds_room_id_round_no"))
        {
            return RoomResult.Conflict("A new round has already started. Reload to see it.");
        }
    }

    /// <summary>The manager restarts: the open or tied round becomes reset and a new round opens with every option. Old votes stay hidden.</summary>
    public async Task<RoomResult> ResetAsync(int roomId, int userId, CancellationToken cancellationToken = default,
        bool recoverUnavailable = false)
    {
        var me = await AccessAsync(roomId, userId, cancellationToken);
        if (me is null) return RoomResult.NotFound;
        if (me.Moderation != "active") return RoomResult.Invalid(SuspendedMessage);
        if (!me.IsManager) return RoomResult.Forbidden("Only the room manager can restart the vote.");
        if (me.Stage != "vote") return RoomResult.Invalid(NotVotingMessage);

        var recommendationIds = await db.Recommendations
            .Where(r => r.RoomId == roomId).OrderBy(r => r.Rank).Select(r => r.Id)
            .ToListAsync(cancellationToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var latest = await LockLatestRoundAsync(roomId, cancellationToken);
            if (latest is null || (latest.Status is not ("open" or "tied") &&
                !(recoverUnavailable && latest.Status == "decided")))
                return RoomResult.Invalid("There is no voting round to restart.");

            if (latest.RoundNo == byte.MaxValue) return RoomResult.Conflict("The room reached its voting round limit.");

            // A final-plan lock may have finished while this request waited for the round.
            if (!await db.Rooms.AnyAsync(r => r.Id == roomId && r.Stage == "vote", cancellationToken))
                return RoomResult.Invalid(NotVotingMessage);

            var eligible = await new CandidateService(db).EligibleSavedIdsAsync(roomId, cancellationToken);
            if (recoverUnavailable)
            {
                var options = await OptionsAsync(latest.Id, cancellationToken);
                // Losing options disappearing must never give the manager another vote against a valid winner.
                var required = latest.Status == "open"
                    ? options
                    : Tally(await VotesAsync(latest.Id, cancellationToken), options).Leaders;
                if (required.All(eligible.Contains))
                    return RoomResult.Conflict("The current round or its leaders are still available.");
            }
            recommendationIds.RemoveAll(id => !eligible.Contains(id));
            if (recommendationIds.Count == 0)
                return RoomResult.Conflict("None of the saved options is currently available.");

            // Preserve completed rounds. Close an open round first so the unique open index never sees two.
            if (latest.Status == "open")
            {
                latest.Status = "reset";
                latest.ClosedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }

            db.VoteRounds.Add(NewRound(roomId, latest.RoundNo + 1, recommendationIds));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return RoomResult.Ok;
        }
        catch (DbUpdateException e) when (Violates(e, "UX_vote_rounds_one_open") || Violates(e, "UQ_vote_rounds_room_id_round_no"))
        {
            return RoomResult.Conflict("A new round has already started. Reload to see it.");
        }
    }

    // ---------- helpers ----------

    private Task<Access?> AccessAsync(int roomId, int userId, CancellationToken cancellationToken)
    {
        var admins = AccountRoles.AdministratorIds(db);
        return db.RoomMembers.AsNoTracking()
            .Where(m => m.RoomId == roomId && m.UserId == userId && m.Status == "joined" && !admins.Contains(userId))
            .Where(m => m.Room.GatherType != "other")
            .Select(m => new Access(m.Id, m.Role == "manager", m.Room.Stage, m.Room.Moderation))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private Task<List<Joined>> JoinedAsync(int roomId, CancellationToken cancellationToken) =>
        db.RoomMembers.AsNoTracking()
            .Where(m => m.RoomId == roomId && m.Status == "joined")
            .OrderBy(m => m.Id)
            .Select(m => new Joined(m.Id, m.UserId))
            .ToListAsync(cancellationToken);

    private Task<List<int>> OptionsAsync(int roundId, CancellationToken cancellationToken) =>
        db.VoteRoundOptions.AsNoTracking()
            .Where(o => o.VoteRoundId == roundId)
            .Select(o => o.RecommendationId)
            .ToListAsync(cancellationToken);

    private Task<List<BallotVote>> VotesAsync(int roundId, CancellationToken cancellationToken) =>
        db.Votes.AsNoTracking()
            .Where(v => v.VoteRoundId == roundId)
            .Select(v => new BallotVote(v.MemberId, v.RecommendationId))
            .ToListAsync(cancellationToken);

    // A revote is the round right after a tied one.
    private async Task<bool> IsRevoteAsync(int roomId, byte roundNo, CancellationToken token)
    {
        var explicitKind = await db.VoteRounds.Where(r => r.RoomId == roomId && r.RoundNo == roundNo)
            .Select(r => r.IsTieRevote).SingleOrDefaultAsync(token);
        return explicitKind ?? await db.VoteRounds.AnyAsync(
            r => r.RoomId == roomId && r.RoundNo == roundNo - 1 && r.Status == "tied", token);
    }

    // The latest round, locked until commit (tracked, so its status can change).
    internal async Task<VoteRound?> LockLatestRoundAsync(int roomId, CancellationToken cancellationToken) =>
        (await db.VoteRounds
            .FromSql($"SELECT TOP (1) * FROM vote_rounds WITH (UPDLOCK, ROWLOCK) WHERE room_id = {roomId} ORDER BY round_no DESC")
            .ToListAsync(cancellationToken))
            .SingleOrDefault();

    // A closed round's result: everyone who voted counts (a member who left later can't reopen it).
    private static TallyResult Tally(IReadOnlyCollection<BallotVote> votes, IReadOnlyCollection<int> options) =>
        VoteTally.Count(votes, votes.Select(v => v.MemberId).Distinct().ToList(), options);

    private static VoteRound NewRound(int roomId, int roundNo, IEnumerable<int> recommendationIds, bool isTieRevote = false) => new()
    {
        RoomId = roomId,
        RoundNo = checked((byte)roundNo),
        IsTieRevote = isTieRevote,
        Status = "open",
        VoteRoundOptions = recommendationIds.Select(id => new VoteRoundOption { RecommendationId = id, RoomId = roomId }).ToList()
    };

    private static bool Violates(DbUpdateException exception, string constraint) =>
        exception.InnerException?.Message.Contains(constraint, StringComparison.OrdinalIgnoreCase) == true;
}
