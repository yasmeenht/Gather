using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Memories;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Services.Memories;

/// <summary>Fills the ViewModels of the Archive and Gallery pages from the album and room services.</summary>
public class MemoriesPageService(AlbumService albums, RoomQueryService rooms, ProfileService profiles, DesignCatalog design)
{
    public const int ArchivePage = 8;

    private static readonly Dictionary<string, string> TypeLabels = new()
    {
        ["restaurant"] = "Food", ["activity"] = "Activity", ["tourism"] = "Trip", ["other"] = "Event"
    };

    public async Task<ArchiveViewModel> ArchiveAsync(int userId, string name, string? filter, CancellationToken token, int show = ArchivePage)
    {
        var all = await albums.ListAsync(userId, null, token);
        var people = await PeopleAsync(userId, name, token);
        var model = new ArchiveViewModel
        {
            Filter = filter is "restaurant" or "activity" or "tourism" or "other" ? filter : "all",
            Gathers = all.Count,
            Memories = all.Sum(album => album.Photos.Length),
            Friends = all.SelectMany(album => album.Members).Where(id => id != "me").Distinct().Count(),
            FrontPhoto = DesignPhoto("lanterns", 300),
            BackPhoto = DesignPhoto("castle", 260)
        };

        string? lastMonth = null;
        var found = all.Where(album => model.Filter == "all" || album.Type == model.Filter).ToList();
        show = Math.Clamp(show, ArchivePage, 600);
        model.Found = found.Count;
        model.ShowNext = found.Count > show ? show + ArchivePage : null;
        foreach (var album in found.Take(show))
        {
            var date = album.Date.Split(' '); // "12 Dec 2026"
            model.Items.Add(new ArchiveItemViewModel
            {
                Album = album,
                TypeLabel = TypeLabels[album.Type],
                NewMonth = album.Mon == lastMonth ? null : album.Mon,
                Day = date[0], Month = date[1], Year = date[2],
                People = Avatars(album, people),
                DrawnCover = DesignPhoto(album.Ph, 900)
            });
            lastMonth = album.Mon;
        }
        return model;
    }

    public async Task<GalleryViewModel?> GalleryAsync(int userId, string name, int roomId, CancellationToken token)
    {
        var album = (await albums.ListAsync(userId, null, token)).FirstOrDefault(album => album.RoomId == roomId);
        return album is null ? null : new GalleryViewModel
        {
            Album = album,
            People = Avatars(album, await PeopleAsync(userId, name, token))
        };
    }

    /// <summary>The other joined members of the album's room, as choices for a tag.</summary>
    public async Task<List<TagChoice>> TagChoicesAsync(int userId, string name, GalleryAlbumRow album, int[] tagged, CancellationToken token)
    {
        var people = await PeopleAsync(userId, name, token);
        return people.Where(person => person.Key != "me" && album.Members.Contains(person.Key)).Select(person =>
        {
            var memberId = int.Parse(person.Key[1..]); // "u12"
            return new TagChoice(memberId, person.Value.Name, tagged.Contains(memberId));
        }).ToList();
    }

    /// <summary>Everyone the person shares a room with. The room service decides whose picture may be seen.</summary>
    private async Task<Dictionary<string, PersonDto>> PeopleAsync(int userId, string name, CancellationToken token)
    {
        var people = (await rooms.GetForUserAsync(userId, name, token)).People.ToDictionary();
        var me = people["me"];
        people["me"] = me with { Avatar = me.Avatar ?? (await profiles.NavbarAsync(userId, token))?.Avatar };
        return people;
    }

    private static List<AvatarViewModel> Avatars(GalleryAlbumRow album, Dictionary<string, PersonDto> people) =>
        album.Members.Select(id => people.GetValueOrDefault(id) ?? new PersonDto(id, id, 0))
            .Select(person => new AvatarViewModel(person.Name, person.C, PageText.ImageUrl(person.Avatar))).ToList();

    private PhotoViewModel DesignPhoto(string key, int width)
    {
        var look = design.Look(key);
        return new PhotoViewModel($"https://images.unsplash.com/photo-{look.UnsplashId}?auto=format&fit=crop&w={width}&q=70",
            look.Scene, look.From, look.To);
    }
}
