using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.FinalPlan;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Prepares the final plan page. Locking and completing are in FinalPlanService.</summary>
public class FinalPlanPageService(PlanPageService plans, VotingService voting, ReservationPageService reservations,
    ProviderDetailsService details, ConversationService conversations, ReplanService replan)
{
    public async Task<FinalPlanViewModel?> BuildAsync(RoomDto room, int userId, CancellationToken token)
    {
        var model = new FinalPlanViewModel
        {
            Room = room,
            IsManager = PlanPageService.IsManager(room),
            IsEventGuest = room.Members.Any(member => member.Id == "me" && member.Guest)
        };
        if (!model.IsEventGuest && (room.EventPlan is null || model.IsManager))
            model.Conversations = (await conversations.ThreadsAsync(int.Parse(room.Id), userId, token))?.Count ?? 0;

        if (room.EventPlan is not null)
        {
            await AddEventAsync(model, room.EventPlan, token);
            model.Cancelled = await replan.CancelledPlanAsync(int.Parse(room.Id), userId, token);
        }
        else if (!await AddPlaceAsync(model, userId, token)) return null;
        return model;
    }

    private async Task AddEventAsync(FinalPlanViewModel model, EventPlanDto plan, CancellationToken token)
    {
        model.Area = Helpers.GuestPlace.Of(model.Room);
        model.Decision = plan.Cancelled ? "Cancelled" : model.IsEventGuest ? "You’re invited" : "Confirmed with the organiser";
        if (model.IsEventGuest)
        {
            model.Name = model.Room.Name;
            model.Photo = await plans.PhotoAsync(model.Room.Type, null, token);
            return;
        }
        model.Name = plan.Organizer;
        model.Price = plan.Total is { } total ? PageText.Number(total) + " JD total" : "";
        model.Photo = await plans.PhotoAsync(model.Room.Type, "partner-" + plan.PartnerId, token);
        model.Reasons = plan.Lines.Select(line => line.Label + (line.Quantity > 1 ? $" × {line.Quantity}" : "") +
            (line.Total is { } price ? $" · {PageText.Number(price)} JD" : "") + (string.IsNullOrEmpty(line.Note) ? "" : " · " + line.Note)).ToList();
    }

    private async Task<bool> AddPlaceAsync(FinalPlanViewModel model, int userId, CancellationToken token)
    {
        var room = model.Room;
        var (options, _) = await plans.OptionsAsync(room, userId, token);
        if (ReservationPageService.Winner(room, options) is not { } winner) return false;

        var round = await voting.GetAsync(int.Parse(room.Id), userId, token);
        var option = await plans.OptionAsync(room, winner, options, token);
        model.Option = option;
        model.Name = winner.Name;
        model.Area = winner.Area;
        model.Price = winner.Price;
        model.Photo = option.Photo;
        model.Decision = Decision(room, round?.Voted ?? room.Members.Count);
        model.Reasons = [model.Decision, .. option.Reasons];
        model.Chips = new[] { winner.Cat, winner.Hours }.Concat(winner.Tags).Where(text => !string.IsNullOrEmpty(text)).ToList();
        model.DirectionsLink = "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(
            winner.Tour is { } tour ? tour.MeetingPoint ?? $"{tour.Places[0].Name} {tour.Places[0].Area}" : $"{winner.Name} {winner.Area}");

        var plan = await reservations.ForRoomAsync(room, options, userId, token);
        if (plan is not null) model.Reservation = await details.ReservationAsync(plan, winner, token);
        model.Cancelled = await replan.CancelledPlanAsync(int.Parse(room.Id), userId, token);
        // A cancelled session cannot be asked for again.
        if (model.Cancelled is { SessionGone: true } && model.Reservation is not null) (model.Reservation.CanAsk, model.Reservation.SessionGone) = (false, true);
        // A tour comes with its own guide.
        if (room.Type == "tourism" && winner.Tour is null) await AddGuidesAsync(model, plan, token);
        return true;
    }

    /// <summary>Once the group has asked a guide, the page names that guide instead of inviting everyone to compare guides.</summary>
    private async Task AddGuidesAsync(FinalPlanViewModel model, RoomReservations? plan, CancellationToken token)
    {
        var guides = await details.GuidesAsync(int.Parse(model.Room.Id), plan?.Winner.Name, null, null, plan, token);
        if (guides.Guides.All(guide => guide.Reservation is null)) return;
        model.GuideCount = await details.GuideCountAsync(token);
        model.Guides = guides;
        model.GuideTitle = "Good places. Even better with a local.";
        model.GuideText = $"Compare local guides for your trip · {model.GuideCount} to meet";
        if (plan is null) return;

        var asked = (await details.AskedGuidesAsync(plan, token)).ToList();
        var chosen = asked.FirstOrDefault(guide => guide.Request!.Status == "confirmed") ?? asked.FirstOrDefault();
        if (chosen is null) return;
        var confirmed = chosen.Request!.Status == "confirmed";
        model.GuideTitle = confirmed ? $"Your guide is {chosen.ProviderName}." : $"You asked {chosen.ProviderName} to guide you.";
        model.GuideText = confirmed ? "Guide confirmed. Their replies are in Messages."
            : "Waiting for their answer. You will get a notification.";
    }

    private static string Decision(RoomDto room, int voters) =>
        room.DecidedBy == "manager" ? "Picked by the manager" : voters > 1 ? $"Decided by {voters} people" : "Decided by a vote";
}
