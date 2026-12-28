using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>What the planning pages (top 3, voting, final plan) share: the room and its saved options.</summary>
public class PlanPageService(RoomQueryService rooms, RecommendationService recommendations, ProviderCatalog providers, DesignCatalog design)
{
    /// <summary>The room for a joined member. Null (a 404) for outsiders, open invitations and event guests.</summary>
    public async Task<RoomDto?> JoinedRoomAsync(int roomId, int userId, string name, CancellationToken token)
    {
        var access = await rooms.FindForMemberAsync(roomId, userId, token);
        if (access is null || access.MyStatus != "joined" || access.IsGuest) return null;
        return await RoomAsync(roomId, userId, name, token);
    }

    public static bool IsManager(RoomDto room) => room.Members.Any(member => member.Host && member.Id == "me");

    /// <summary>One room as this member may see it; null for everybody else.</summary>
    public async Task<RoomDto?> RoomAsync(int roomId, int userId, string name, CancellationToken token)
    {
        var all = await rooms.GetForUserAsync(userId, name, token);
        return all.Rooms.OfType<RoomDto>().FirstOrDefault(room => room.Id == roomId.ToString());
    }

    /// <summary>The saved top 3. Before matching there is nothing to read yet.</summary>
    public async Task<(IReadOnlyList<RecommendationItemDto> Items, string? Message)> OptionsAsync(RoomDto room, int userId, CancellationToken token)
    {
        if (room.Stage is "setup" or "prefs") return ([], null);
        var saved = await recommendations.GetAsync(int.Parse(room.Id), userId, token);
        return (saved?.Items ?? [], saved?.Message);
    }

    public async Task<OptionViewModel> OptionAsync(RoomDto room, RecommendationItemDto item, IReadOnlyList<RecommendationItemDto> all, CancellationToken token)
    {
        var provider = await providers.FindAsync(item.ProviderId, all.Select(option => option.ProviderId), token);
        var photoKey = string.IsNullOrEmpty(item.Ph) ? design.Type(room.Type).Ph : item.Ph;

        return new OptionViewModel
        {
            RoomId = int.Parse(room.Id),
            Name = item.Name,
            Area = item.Area,
            City = OptionFacts.CityOutsideArea(item),
            Place = OptionFacts.Where(item),
            Category = OptionFacts.Category(item),
            Tags = item.Tags.ToList(),
            Reviews = item.Reviews,
            Price = item.Price,
            Offer = item.Offer is { } offer ? $"{offer.Title}, {offer.Percent}% off" : null,
            Rating = item.Rating is null ? null : PageText.Number(item.Rating.Value),
            Hours = item.Hours,
            Tour = item.Tour,
            Photo = item.Tour?.Photo is { } picture ? Photo(null, photoKey) with { Url = picture } : Photo(provider, photoKey),
            Reasons = OptionFacts.Reasons(room.City, item, all),
            Session = item.Session is null ? null : $"{PageText.ShortDay(item.Session.Date)} · {PageText.AmericanTime(item.Session.Time)}",
            NewPrice = item.PriceChanged ? PageText.Money(item.CurrentPricePerPerson) : null,
            Unavailable = item.Available == false,
            UnavailableReason = item.UnavailableReason,
            ProviderId = provider?.Id,
            ProviderName = provider?.Name ?? "",
            IsRestaurant = provider?.Type == "restaurant"
        };
    }

    /// <summary>The photo of one partner, or the stock photo of the room type.</summary>
    public async Task<PhotoViewModel> PhotoAsync(string roomType, string? providerId, CancellationToken token) =>
        Photo(providerId is null ? null : await providers.FindAsync(providerId, token), design.Type(roomType).Ph);

    private PhotoViewModel Photo(ProviderDto? provider, string photoKey)
    {
        var stock = design.LocalPhoto(photoKey);
        var picture = provider?.Photos.FirstOrDefault(photo => photo.Cover)?.Url ?? "";
        if (picture == "") picture = provider?.Photos.FirstOrDefault()?.Url ?? "";
        return picture == "" ? stock : stock with { Url = picture };
    }

    public static AvatarViewModel Avatar(MemberDto member, string cssClass = "") =>
        new(member.Name, member.C, PageText.ImageUrl(member.Avatar), cssClass);
}
