using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Voting;
using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Prepares the voting page. The rules (who won, ties, the seal) are decided in VotingService.</summary>
public class VotingPageService(PlanPageService plans, VotingService voting)
{
    public async Task<VotingViewModel> BuildAsync(RoomDto room, IReadOnlyList<RecommendationItemDto> items, int userId, CancellationToken token)
    {
        var round = room.Stage is "vote" or "final" or "done"
            ? await voting.GetAsync(int.Parse(room.Id), userId, token) : null;
        var allowed = round?.Allowed ?? [];
        var complete = round?.Complete ?? false;
        var total = round?.Total ?? room.Members.Count(member => member.Joined);
        var tie = round is { Tie: true } && round.TieBreak != "match";

        var options = new List<VotingOptionViewModel>();
        for (var index = 0; index < items.Count; index++)
        {
            var inThisRound = allowed.Contains(index);
            var unavailable = items[index].Available == false;
            int? votes = complete ? round!.Counts![index] : null;
            options.Add(new VotingOptionViewModel
            {
                Id = items[index].Id,
                Index = index,
                Option = await plans.OptionAsync(room, items[index], items, token),
                InThisRound = inThisRound,
                IsMine = round?.Mine == index,
                IsWinner = round?.Winner == index,
                Unavailable = unavailable,
                CanVote = room.Stage == "vote" && !complete && inThisRound && !unavailable,
                Votes = votes,
                Percent = votes is null || total == 0 ? 0 : votes.Value * 100m / total
            });
        }

        var leaders = (round?.Top ?? []).Where(index => index < options.Count).Select(index => options[index]).ToList();
        var model = new VotingViewModel
        {
            RoomId = room.Id,
            RoomName = room.Name,
            IsManager = room.Members.Any(member => member.Host && member.Id == "me"),
            Round = round?.Round,
            IsRevote = round?.Revote ?? false,
            Complete = complete,
            Voted = round?.Voted ?? 0,
            Total = total,
            Voters = room.Members.Where(member => member.Joined)
                .Select(member => new VoterViewModel(PlanPageService.Avatar(member, "sm"),
                    member.Voted || (round?.VotedBy.Contains(member.Id) ?? false))).ToList(),
            Options = options,
            Winner = options.FirstOrDefault(option => option.IsWinner),
            Tie = tie,
            ManagerPicks = round?.ManagerPicks ?? false,
            WonByMatch = round?.TieBreak == "match",
            Leaders = leaders
        };

        // Once there is a winner that can still be booked, a lost option no longer matters.
        // In a tie only the tied options matter, exactly as the service decides it.
        var resultStands = model.Winner is { Unavailable: false };
        var deciding = model.Tie || model.ManagerPicks ? leaders : options.Where(option => option.InThisRound).ToList();
        if (room.Stage == "vote" && !resultStands) model.Lost = deciding.Where(option => option.Unavailable).ToList();
        model.CanRestart = options.Any(option => !option.Unavailable);

        if ((model.Tie || model.WonByMatch) && leaders.Count >= 2)
        {
            model.Compared = leaders;
            model.CompareRows = OptionFacts.Table(leaders.Select(option => items[option.Index]).ToList());
        }
        return model;
    }

    /// <summary>The lock dialog for one option, starting from its session or from the time that suits everyone.</summary>
    public static LockPlanViewModel LockDialog(RoomDto room, RecommendationItemDto item)
    {
        var time = item.Session is not null ? TimeOnly.Parse(item.Session.Time) : item.SuggestedTime ?? new TimeOnly(20, 0);
        return new LockPlanViewModel
        {
            RoomId = int.Parse(room.Id),
            RecommendationId = item.Id,
            Date = item.Session?.Date ?? item.SuggestedDate ?? room.StartDate,
            Time = time,
            FirstDay = room.StartDate,
            LastDay = room.EndDate,
            FixedTime = item.Session is not null || item.DepartureId is not null
        };
    }
}
