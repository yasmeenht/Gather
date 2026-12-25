using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Recommendations;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Prepares the top 3 page and the combine page from the saved shortlist. It never starts matching.</summary>
public class RecommendationsPageService(PlanPageService plans)
{
    public async Task<RecommendationsViewModel> TopThreeAsync(RoomDto room, RecommendationsPayloadDto shortlist, CancellationToken token)
    {
        var model = new RecommendationsViewModel
        {
            RoomId = room.Id,
            RoomName = room.Name,
            IsManager = PlanPageService.IsManager(room),
            VotingHasStarted = room.Stage is "vote" or "final" or "done",
            Waiting = PlanWaiting.For(room, shortlist, "Index")
        };
        if (model.Waiting is not null) return model;

        foreach (var item in shortlist.Items)
            model.Options.Add(await plans.OptionAsync(room, item, shortlist.Items, token));
        if (model.Options.Count > 0) model.Why = new WhyTheseViewModel(model.Options.Count, shortlist.Items[0].RankedBy, shortlist.Items[0].ScoringVersion);

        // One or two options is a valid result too, with a simpler page.
        if (model.Options.Count < 3)
        {
            model.Few = Few(room, shortlist, model.Options);
            return model;
        }

        model.CompareRows = OptionFacts.Table(shortlist.Items);
        model.Summary = Summary(room);
        if (shortlist.WithoutGuide) model.Summary.Insert(1, "Without a guide");
        return model;
    }

    public CombineViewModel Combine(RoomDto room, RecommendationsPayloadDto shortlist)
    {
        var joined = room.Members.Where(member => member.Joined).ToList();
        var model = new CombineViewModel
        {
            RoomId = room.Id,
            IsManager = PlanPageService.IsManager(room),
            People = joined.Count,
            HasSharedTime = room.Preferences?.GetValueOrDefault("group")?.AvailabilityStatus == "shared",
            Options = shortlist.Items.Count,
            Members = joined.Take(6).Select(member =>
                new CombineMemberViewModel(PlanPageService.Avatar(member, "sm"), member.Name.Split(' ')[0], member.Prefs)).ToList(),
            Waiting = PlanWaiting.For(room, shortlist, "Combine")
        };
        if (model.Waiting is null && shortlist.Items.Count == 0) model.Few = Few(room, shortlist, []);
        return model;
    }

    private static FewOptionsViewModel Few(RoomDto room, RecommendationsPayloadDto shortlist, List<OptionViewModel> options)
    {
        var canVote = options.Count > 0 && room.Stage == "recs";
        return new FewOptionsViewModel
        {
            RoomId = room.Id,
            RoomName = room.Name,
            Message = shortlist.WithoutGuide ? "You visit these places without a guide. " + shortlist.Message : shortlist.Message,
            Options = options,
            CanStartVoting = canVote && PlanPageService.IsManager(room),
            ManagerStartsVoting = canVote && !PlanPageService.IsManager(room)
        };
    }

    private static List<string> Summary(RoomDto room)
    {
        var people = $"{room.Members.Count(member => member.Joined)} people";
        if (room.Preferences is null || room.Preferences.Count == 0) return [people, "Waiting for preferences"];
        var choices = room.Preferences.Values.SelectMany(group => group.Selections.Values).SelectMany(labels => labels).Distinct().Take(4);
        return [people, .. choices];
    }
}
