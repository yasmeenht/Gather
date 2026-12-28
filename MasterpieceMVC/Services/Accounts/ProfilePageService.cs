using System.Globalization;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Account;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Services.Accounts;

/// <summary>Fills the ViewModels of the profile page.</summary>
public class ProfilePageService(ProfileService profiles, RoomQueryService rooms, DesignCatalog design)
{
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");

    public async Task<ProfileViewModel?> IndexAsync(int userId, string name, CancellationToken token)
    {
        var data = await profiles.GetAsync(userId, token);
        if (data is null) return null;

        // An administrator never joins rooms, so their profile simply has no Gathers.
        var finished = (await rooms.GetForUserAsync(userId, name, token)).Rooms.OfType<RoomDto>()
            .Where(room => room.Stage == "done" && room.Members.Any(member => member.Id == "me" && member.Joined)).ToList();
        var pinned = await profiles.PinnedAsync(userId, token);
        return new ProfileViewModel
        {
            Data = data,
            Avatar = Avatar(userId, data.Profile, "xl"),
            Tagged = await profiles.TaggedAsync(userId, token),
            Gathers = finished.Select(room => new ProfileGather(int.Parse(room.Id, CultureInfo.InvariantCulture), room.Name,
                    FinishedOn(room), DesignPhoto(design.Type(room.Type).Ph, 200), pinned.Contains(int.Parse(room.Id, CultureInfo.InvariantCulture))))
                .OrderByDescending(gather => gather.Pinned).ThenByDescending(gather => gather.Date.Date).ToList(),
            Friends = finished.SelectMany(room => room.Members).Where(member => member.Joined && member.Id != "me")
                .Select(member => member.Id).Distinct().Count(),
            PlacePhotos = data.SavedPlaces.ToDictionary(place => place.Id, place => DesignPhoto(place.K, 300))
        };
    }

    public async Task<EditProfileViewModel?> EditAsync(int userId, CancellationToken token)
    {
        var data = await profiles.GetAsync(userId, token);
        return data is null ? null : new EditProfileViewModel
        {
            FullName = data.Profile.Name, Handle = data.Profile.User, Bio = data.Profile.Bio, CityId = data.Profile.CityId,
            Interests = string.Join(", ", data.Interests), Avatar = Avatar(userId, data.Profile, "lg"),
            Cities = await profiles.CitiesAsync(token)
        };
    }

    private static DateTime FinishedOn(RoomDto room) => room.CompletedAt is { } done
        ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(done, DateTimeKind.Utc), Amman)
        : room.EndDate.ToDateTime(TimeOnly.MinValue);

    // Every person keeps the same colour: their id decides it.
    private static AvatarViewModel Avatar(int userId, ProfileDetails me, string size) =>
        new(me.Name, userId % 6, PageText.ImageUrl(me.Avatar), size);

    private PhotoViewModel DesignPhoto(string key, int width)
    {
        var look = design.Look(key);
        return new PhotoViewModel($"https://images.unsplash.com/photo-{look.UnsplashId}?auto=format&fit=crop&w={width}&q=70",
            look.Scene, look.From, look.To);
    }
}
