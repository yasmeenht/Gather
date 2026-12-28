using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>
/// Combine and Recommendations: why there is no shortlist yet, and the one action that helps.
/// Opening a page only reads. Only the manager starts matching, once, with "Find the top 3".
/// </summary>
public static class PlanWaiting
{
    /// <summary>Null when the page can show its normal content. from is the page to come back to: "Index" or "Combine".</summary>
    public static PlanWaitingViewModel? For(RoomDto room, RecommendationsPayloadDto shortlist, string from)
    {
        if (shortlist.Items.Count > 0 || room.Stage is not ("setup" or "prefs" or "recs")) return null;

        var me = room.Members.First(member => member.Id == "me");
        var joined = room.Members.Where(member => member.Joined).ToList();
        var pending = room.Members.Count - joined.Count;
        var submitted = joined.Count(member => member.Prefs);
        var back = new StateButton("Back to room", PageLinks.Room(room.Id));

        if (pending > 0)
        {
            var invitations = pending == 1 ? "1 invitation" : $"{pending} invitations";
            const string text = "Gather finds the top 3 once everyone invited has accepted or declined.";
            if (!me.Host) return Card(room, "Waiting for " + invitations, text, back);
            return Card(room, "Waiting for invitation responses",
                $"{invitations} still pending. {text} You can also continue without them.",
                new StateButton("Continue without pending invitees", $"/Recommendations/ContinueWithoutPending/{room.Id}?from={from}", Post: true)
                {
                    Confirm = new ConfirmText("Continue without them?",
                        "Every invitation that is still pending will be cancelled. Those people can no longer join with it, " +
                        "and the group plans with the members who have joined.",
                        "Cancel pending invitations", "Keep waiting")
                },
                new StateButton("Manage invitations", PageLinks.Invite(room.Id)));
        }
        if (joined.Count < RecommendationService.SmallestGroup)
            return me.Host ? Card(room, "Your group needs one more person", "Gather finds places that suit a whole group. Invite at least one person, and wait until they join and add their preferences.",
                new StateButton("Invite people", PageLinks.Invite(room.Id)), back) : Card(room, "Your group needs one more person", RecommendationService.TooFewPeople, back);
        if (submitted < joined.Count)
            return Card(room, "Waiting for everyone’s preferences",
                $"{submitted} of {joined.Count} submitted. Gather finds the top 3 when everyone is done.",
                me.Prefs ? back : new StateButton("Add your preferences", PageLinks.Preferences(room.Id)));

        if (shortlist.State == "noTours")
        {
            const string choice = "Your trip looks for a tour with a guide.";
            return me.Host
                ? Card(room, "No guided tour fits yet", $"{shortlist.Message} {choice} You can keep waiting for one, or look at places your group visits on its own.",
                    new StateButton("Look at places without a guide", $"/Recommendations/WithoutGuide/{room.Id}?from={from}", Post: true)
                    {
                        Confirm = new ConfirmText("Continue without a guide?",
                            "Gather will suggest places to visit on your own. Nobody leads the trip, and only the entry fees count in the price. Everyone in the group is told.",
                            "Continue without a guide", "Keep looking for a tour")
                    }, back)
                : Card(room, "No guided tour fits yet", $"{shortlist.Message} {choice} The room manager can keep waiting, or choose places without a guide.", back);
        }
        if (shortlist.State == "noCandidates")
            return Card(room, "Nothing fits everyone yet",
                string.IsNullOrEmpty(shortlist.Message)
                    ? "No open option fits every date, budget and setting the group chose. We won’t suggest places that don’t fit."
                    : shortlist.Message, me.Host && shortlist.WithoutGuide ? [Guided(room, from), back] : [back]);

        // Everyone is ready and nothing is saved yet.
        return me.Host
            ? Card(room, "Everyone is ready",
                (shortlist.WithoutGuide ? "Gather looks for places you visit without a guide. " : "") +
                "Find the top 3 for the whole group. The shortlist is saved once and stays the same for everyone.",
                shortlist.WithoutGuide ? [Find(room, from, "Find the top 3"), Guided(room, from), back] : [Find(room, from, "Find the top 3"), back])
            : Card(room, "Everyone is ready", "The room manager will find the top 3 for the group. Check back soon.", back);
    }

    /// <summary>Matching or cancelling invitations did not work: the message stays on the page.</summary>
    public static PlanWaitingViewModel Problem(RoomDto room, string from, string heading, string text)
    {
        var again = heading == MatchingFailed
            ? Find(room, from, "Try again")
            : new StateButton("Check again", from == "Combine" ? PageLinks.Combine(room.Id) : PageLinks.Recommendations(room.Id));
        return Card(room, heading, text, again, new StateButton("Back to room", PageLinks.Room(room.Id)));
    }

    public const string MatchingFailed = "We couldn’t find your top 3";

    private static StateButton Guided(RoomDto room, string from) => new("Look for guided tours again", $"/Recommendations/WithGuide/{room.Id}?from={from}", Post: true);

    private static StateButton Find(RoomDto room, string from, string text) =>
        new(text, $"/Recommendations/Find/{room.Id}?from={from}", Post: true);

    private static PlanWaitingViewModel Card(RoomDto room, string heading, string text, params StateButton[] buttons)
    {
        var problem = heading.Contains("couldn’t") || heading.Contains("isn’t available") || heading.Contains("weren’t");
        var ready = heading.Contains("ready", StringComparison.OrdinalIgnoreCase);
        return new PlanWaitingViewModel(room.Id, room.Name, new EmptyStateViewModel
        {
            Heading = "h1",
            Role = problem ? "alert" : "status",
            Stickers = [problem ? ("coral", "alert") : ready ? ("mint", "other") : ("but", "clock")],
            Title = heading,
            Text = text,
            Buttons = buttons.ToList()
        });
    }
}
