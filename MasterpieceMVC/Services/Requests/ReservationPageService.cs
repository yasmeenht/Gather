using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Models.Dtos.Requests;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.FinalPlan;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Tours;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Requests;

/// <summary>Prepares the reservation parts of a locked plan. The rules are checked again in RequestService.</summary>
public class ReservationPageService(RequestService requests, ProviderCatalog catalog, GatherDbContext db)
{
    /// <summary>The locked plan with its requests. Null while the room has no locked plan, and for events.</summary>
    public async Task<RoomReservations?> ForRoomAsync(RoomDto room, IReadOnlyList<RecommendationItemDto> options, int userId, CancellationToken token)
    {
        if (room.Stage != "final" || room.Type == "other") return null;
        if (Winner(room, options) is not { } winner) return null;
        var all = await requests.ForRoomAsync(int.Parse(room.Id), userId, token) ?? [];
        return new RoomReservations(room, winner, all);
    }

    /// <summary>The option the group chose.</summary>
    public static RecommendationItemDto? Winner(RoomDto room, IReadOnlyList<RecommendationItemDto> options)
    {
        var index = int.TryParse(room.Winner, out var number) ? number : 0;
        return options.ElementAtOrDefault(index);
    }

    /// <summary>The request to one provider, filled from the locked plan. Null when this provider is not part of the plan.</summary>
    public async Task<ReserveViewModel?> RequestAsync(RoomReservations plan, int partnerId, string? language, CancellationToken token)
    {
        var provider = await catalog.FindAsync("partner-" + partnerId, token);
        if (provider is null || !plan.Includes(provider)) return null;

        var room = plan.Room;
        var planTime = TimeOnly.TryParse(room.Time, out var time) ? time : (TimeOnly?)null;
        var model = new ReserveViewModel
        {
            RoomId = room.Id,
            PartnerId = partnerId,
            ProviderName = provider.Name,
            IsGuide = provider.Type == "guide",
            RoomName = room.Name,
            Place = provider.Type == "guide" ? plan.Winner.Name : provider.Name,
            Occasion = room.Type switch { "tourism" => "Group trip", "activity" => "Group activity", _ => "Group meal" },
            ManagerName = room.Members.First(member => member.Id == "me").Name,
            GroupSize = (short)room.Members.Count(member => member.Joined),
            UsesLockedTime = provider.Type is "restaurant" or "guide",
            Date = room.PlannedDate ?? room.StartDate,
            Time = planTime ?? new TimeOnly(18, 0)
        };
        model.HasTime = !model.UsesLockedTime || (room.PlannedDate is not null && planTime is not null);
        var planWhen = When(model.Date, model.Time);

        if (provider.Type == "activity") UseSession(model, plan.Winner, provider);
        if (provider.Type == "guide" && plan.Winner.Tour is { } tour) await UseTourAsync(model, plan.Winner, tour, provider, language, token);
        else if (provider.Type == "guide") UseGuide(model, provider, language);

        if (provider.Type == "restaurant" && model.HasTime &&
            await RestaurantPrice.CurrentAsync(db, partnerId, model.Date, model.Time, model.GroupSize, token) is { } price)
        {
            model.MealPrice = $"About {PageText.Money(Math.Round(price.PerPerson, 2))} per person";
            model.MealOffer = price.Offer is { } offer ? $"Includes “{offer.Title}”, {offer.Percent}% off. It stays yours once the request is sent." : null;
        }
        model.When = When(model.Date, model.Time);
        if (plan.Winner.Session is not null && model.When != planWhen) model.PlanWhen = planWhen;
        return model;
    }

    /// <summary>The session the group voted for, or the provider's session at the locked time.</summary>
    private static void UseSession(ReserveViewModel model, RecommendationItemDto winner, ProviderDto provider)
    {
        if (winner.Session is not null)
        {
            model.SessionId = winner.Session.Id;
            model.Date = winner.Session.Date;
            model.Time = TimeOnly.Parse(winner.Session.Time);
            return;
        }
        var date = model.Date.ToString("yyyy-MM-dd");
        var time = model.Time.ToString("HH:mm");
        var match = provider.Workspace.Sessions.FirstOrDefault(session => session.Date == date && session.Time == time);
        if (match is not null) model.SessionId = int.Parse(match.Id.Replace("session-", ""));
    }

    /// <summary>The tour the group voted for, with the parts of its full price.</summary>
    private async Task UseTourAsync(ReserveViewModel model, RecommendationItemDto winner, TourFacts tour, ProviderDto provider, string? language, CancellationToken token)
    {
        model.Tour = tour;
        model.IsDeparture = winner.DepartureId.HasValue;
        model.Place = tour.Name;
        if (string.IsNullOrEmpty(language)) return;
        model.LanguageId = await db.Tags.Where(tag => tag.Kind == "language" && tag.Name == language &&
            (db.ListingTags.Any(link => link.TagId == tag.Id && link.ListingId == tour.Id) || db.PartnerTags.Any(link => link.TagId == tag.Id && link.PartnerId == tour.GuideId))).Select(tag => (int?)tag.Id).FirstOrDefaultAsync(token);
        if (model.LanguageId.HasValue) model.Language = language;
    }

    private static void UseGuide(ReserveViewModel model, ProviderDto provider, string? language)
    {
        var place = provider.Workspace.Service?.Places.FirstOrDefault(entry => ProviderDetailsService.SamePlace(entry.Name, model.Place));
        if (place is not null)
        {
            model.GuidePlaceId = place.Id;
            model.GuideRate = ProviderDetailsService.Rate(place) + (string.IsNullOrEmpty(place.Offer) ? "" : " · " + place.Offer);
        }
        if (!string.IsNullOrEmpty(language) && provider.Workspace.Profile.LanguageIds?.TryGetValue(language, out var id) == true)
        {
            model.Language = language;
            model.LanguageId = id;
        }
    }

    private static string When(DateOnly date, TimeOnly time) => $"{PageText.LongDay(date)} · {PageText.AmericanTime(time.ToString("HH:mm"))}";
}

/// <summary>A locked plan, the place that won, and the group's requests (newest first).</summary>
public class RoomReservations(RoomDto room, RecommendationItemDto winner, IReadOnlyList<RoomReservationDto> requests)
{
    public RoomDto Room => room;
    public RecommendationItemDto Winner => winner;
    public bool IsManager { get; } = PlanPageService.IsManager(room);

    /// <summary>A group can ask the place it chose and, on a trip, a guide who knows that place.</summary>
    public bool Includes(ProviderDto provider) => !provider.Destination &&
        (provider.Id == winner.ProviderId || (winner.Tour is null && room.Type == "tourism" && ProviderDetailsService.GuideCovers(provider, winner.Name)));

    public ReservationStateViewModel? For(ProviderDto provider)
    {
        if (!Includes(provider)) return null;
        // The newest request counts after a decline and a second request.
        var request = requests.FirstOrDefault(row => row.PartnerId == provider.Id);
        return new ReservationStateViewModel
        {
            RoomId = room.Id,
            PartnerId = int.Parse(provider.Id.Replace("partner-", "")),
            ProviderName = provider.Name,
            IsGuide = provider.Type == "guide",
            CanAsk = IsManager && (request is null || !RequestStatus.IsLive(request.Status)),
            Request = request
        };
    }
}
