using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>The one next action of a room. The dashboard, the rooms list and the room page all show the same one.</summary>
/// <param name="NeedsYou">The room is waiting for this person.</param>
public record RoomStatus(string Text, string Button, string Link, string Style = "a", bool NeedsYou = false)
{
    public static RoomStatus For(RoomListItem item)
    {
        if (item is not RoomDto room)
            return new("Invitation awaiting your response", "View invitation", PageLinks.Room(item.Id), NeedsYou: true);

        var me = room.Members.First(member => member.Id == "me");
        var joined = room.Members.Where(member => member.Joined).ToList();
        var pending = room.Members.Count - joined.Count;
        var submitted = joined.Count(member => member.Prefs);

        if (room.AdminStatus == "Suspended")
            return new("Room suspended", "Open room", PageLinks.Room(room.Id));

        if (room.Type == "other" && room.Stage is not ("final" or "done"))
            return me.Host
                ? new("Choose organisers and plan with them", "Your Event Studios", PageLinks.EventOffers(room.Id), NeedsYou: true)
                : new("The event is being planned", "Open room", PageLinks.Room(room.Id));
        if (room is { Stage: "final", EventPlan.Cancelled: true })
            return new("This event was cancelled", "Open room", PageLinks.Room(room.Id), NeedsYou: me.Host);

        if (room.Stage is "setup" or "prefs" or "recs")
        {
            // A plan needs a second person. Until somebody joins, inviting is the only step that helps.
            if (me.Host && joined.Count == 1 && pending == 0)
                return new(me.Prefs ? "Your group needs one more person" : "Set up your Gather", "Invite members", PageLinks.Invite(room.Id), NeedsYou: true);
            if (!me.Prefs)
                return new($"Add your preferences · {submitted} of {joined.Count} submitted", "Add preferences",
                    PageLinks.Preferences(room.Id), NeedsYou: true);
            if (pending > 0)
            {
                var text = $"{pending} pending {(pending == 1 ? "invitation" : "invitations")}";
                return me.Host
                    ? new(text, "Manage invitations", PageLinks.Invite(room.Id), NeedsYou: true)
                    : new(text, "Open room", PageLinks.Room(room.Id));
            }
            if (submitted < joined.Count)
                return new($"Waiting for preferences · {submitted} of {joined.Count} submitted", "Open room", PageLinks.Room(room.Id));
            if (room.Stage == "recs")
                return new("Recommendations ready", "See top 3", PageLinks.Recommendations(room.Id), "c", NeedsYou: true);

            // Only the manager starts matching, once.
            return me.Host
                ? new("Everyone has submitted", "Find the top 3", PageLinks.Combine(room.Id), NeedsYou: true)
                : new("Everyone has submitted · waiting for the manager", "Open room", PageLinks.Room(room.Id));
        }

        if (room.Stage == "vote") return ForVoting(room, me, joined);
        if (room.Stage == "final")
            return new((room.PlannedDate ?? room.EndDate) < PartnerVisibility.AmmanToday() ? "The day has passed" : "Final plan ready", "View plan", PageLinks.FinalPlan(room.Id), "c");
        return new("Completed", "View memories", PageLinks.Archive, "c");
    }

    private static RoomStatus ForVoting(RoomDto room, MemberDto me, List<MemberDto> joined)
    {
        var count = $"{joined.Count(member => member.Voted)} of {joined.Count} voted";
        var link = PageLinks.Voting(room.Id);

        switch (room.VoteOutcome)
        {
            case "winner":
                return me.Host
                    ? new($"Voting closed · {count}", "Lock the final plan", link, "c", NeedsYou: true)
                    : new($"Voting closed · {count}", "See results", link, "c");
            case "revote":
                return me.Host
                    ? new($"It’s a tie · {count}", "Start the revote", link, NeedsYou: true)
                    : new($"It’s a tie · {count}", "See results", link);
            case "managerPicks":
                return me.Host
                    ? new($"Still tied · {count}", "Choose the winner", link, NeedsYou: true)
                    : new("Still tied · the manager is choosing", "See results", link);
            default:
                return me.Voted
                    ? new($"You voted · {count}", "See voting", link, "b")
                    : new($"Your vote is needed · {count}", "Vote now", link, "b", NeedsYou: true);
        }
    }
}
