using MasterpieceMVC.Models.ViewModels.Memories;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Memories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Finished Gathers and their shared galleries. AlbumService checks membership on every action.</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MemoriesController(SiteSettingsService settings, AlbumService albums, MemoriesPageService pages) : Controller
{
    private const long UploadLimit = 200 * 1024 * 1024;

    [HttpGet]
    public async Task<IActionResult> Archive(string? type, CancellationToken token, int show = MemoriesPageService.ArchivePage) =>
        View(await pages.ArchiveAsync(User.UserId(), User.FullName(), type, token, show));

    /// <summary>The gallery of a room. Without a room it opens the newest one; old links may name an album instead.</summary>
    [HttpGet]
    public async Task<IActionResult> Gallery(int? id, int? album, CancellationToken token)
    {
        if (id is { } room && !await albums.CanViewAsync(User.UserId(), room, byRoom: true, token)) return NotFound();
        if (id is null && album is { } key && !await albums.CanViewAsync(User.UserId(), key, byRoom: false, token)) return NotFound();

        var site = await settings.GetAsync(token);
        if (!site.Galleries) return View("GalleriesOff");
        if (id is null)
        {
            var newest = (await albums.ListAsync(User.UserId(), album, token)).FirstOrDefault();
            return newest is null ? View("NoMemories") : RedirectToAction(nameof(Gallery), new { id = newest.RoomId, album = (int?)null });
        }

        var model = await pages.GalleryAsync(User.UserId(), User.FullName(), id.Value, token);
        if (model is null) return NotFound();
        model.CanReport = site.PhotoReporting && !model.Album.ReadOnly;
        model.JustAdded = TempData["PhotosAdded"] as int?;
        return View(model);
    }

    /// <summary>The short story of the day. The page loads it afterwards, because the AI may need a few seconds.</summary>
    [HttpGet]
    public async Task<IActionResult> Recap(int id, [FromServices] MemoryRecapWriter recaps, CancellationToken token)
    {
        var recap = await recaps.RecapAsync(id, User.UserId(), token);
        return recap is null ? NotFound() : PartialView("_Recap", recap);
    }

    // ---------- the look of the gallery (id is the album, room is the page to return to) ----------

    /// <summary>A theme sets the colours, the texture, the frame and the decorations in one go.</summary>
    [HttpPost]
    public async Task<IActionResult> Theme(int id, int room, AlbumStyleInput style, CancellationToken token)
    {
        var choice = GalleryChoices.Themes.FirstOrDefault(item => item.Key == style.Theme);
        if (choice is null) return BadRequest();
        return await SaveStyle(id, room, style with
        {
            Theme = choice.Key, Background = choice.Background, Accent = choice.Accent, Texture = choice.Texture, Frame = choice.Frame,
            ShowTape = choice.Tape, ShowPins = choice.Pins, ShowDoodles = choice.Doodles, ShowExtras = choice.Extras
        }, token);
    }

    [HttpPost]
    public Task<IActionResult> Style(int id, int room, AlbumStyleInput style, CancellationToken token) => SaveStyle(id, room, style, token);

    private async Task<IActionResult> SaveStyle(int id, int room, AlbumStyleInput style, CancellationToken token)
    {
        if (!ModelState.IsValid) return Invalid(room);
        return Finish(await albums.StyleAsync(User.UserId(), id, style, token), room);
    }

    // ---------- photos ----------

    [HttpGet]
    public async Task<IActionResult> AddPhotos(int id, CancellationToken token)
    {
        var album = (await albums.ListAsync(User.UserId(), id, token)).SingleOrDefault();
        if (album is null) return NotFound();
        var people = await pages.TagChoicesAsync(User.UserId(), User.FullName(), album, [], token);
        return PartialView("_AddPhotos", new AddPhotosViewModel(album.Id, album.RoomId, people));
    }

    /// <summary>Saves the chosen photos one after another and stops at the first problem.</summary>
    [HttpPost]
    [RequestSizeLimit(UploadLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
    public async Task<IActionResult> AddPhotos(int id, int room, List<NewPhotoInput> photos, CancellationToken token)
    {
        if (!ModelState.IsValid) return Invalid(room);
        var album = (await albums.ListAsync(User.UserId(), id, token)).SingleOrDefault();
        if (album is null) return NotFound();

        var added = 0;
        var result = new GalleryResult(StatusCodes.Status201Created);
        foreach (var photo in photos)
        {
            result = await albums.UploadAsync(User.UserId(), id, new AlbumUpload(photo.File, photo.Caption, album.Location), token);
            if (result.NewId is not { } photoId) break;
            added++;
            if (photo.TagIds.Length > 0) result = await albums.TagsAsync(User.UserId(), photoId, new PhotoTagsInput(photo.TagIds), token);
            if (result.Message is not null) break;
        }
        TempData["PhotosAdded"] = added;
        return Finish(result, room, "Photos added");
    }

    [HttpPost]
    public async Task<IActionResult> EditPhoto(int id, int room, AlbumPhotoInput photo, CancellationToken token)
    {
        if (!ModelState.IsValid) return Invalid(room);
        return Finish(await albums.EditPhotoAsync(User.UserId(), id, photo, token), room);
    }

    /// <summary>Puts a photo at another place in the album. Used by the arrows and by dragging.</summary>
    [HttpPost]
    public async Task<IActionResult> MovePhoto(int id, int room, int photoId, int position, CancellationToken token)
    {
        var album = (await albums.ListAsync(User.UserId(), id, token)).SingleOrDefault();
        if (album is null) return NotFound();
        var order = album.Photos.Select(photo => photo.Id).ToList();
        if (!order.Remove(photoId)) return NotFound();
        order.Insert(Math.Clamp(position, 0, order.Count), photoId);
        return Finish(await albums.OrderAsync(User.UserId(), id, new PhotoOrderInput(order.ToArray()), token), room);
    }

    [HttpPost]
    public async Task<IActionResult> DeletePhoto(int id, int room, CancellationToken token) =>
        Finish(await albums.DeletePhotoAsync(User.UserId(), id, token), room, "Photo removed");

    [HttpPost]
    public async Task<IActionResult> LikePhoto(int id, int room, CancellationToken token) =>
        Finish(await albums.LikeAsync(User.UserId(), id, token), room);

    [HttpGet]
    public async Task<IActionResult> TagPeople(int id, int room, CancellationToken token)
    {
        var model = await pages.GalleryAsync(User.UserId(), User.FullName(), room, token);
        var photo = model?.Album.Photos.SingleOrDefault(photo => photo.Id == id);
        if (model is null || photo is null) return NotFound();
        var people = await pages.TagChoicesAsync(User.UserId(), User.FullName(), model.Album, photo.TagIds, token);
        return PartialView("_TagPeople", new TagPeopleViewModel
        {
            PhotoId = id, RoomId = room, People = people,
            OtherTags = photo.TagIds.Except(people.Select(person => person.UserId)).ToList()
        });
    }

    [HttpPost]
    public async Task<IActionResult> TagPeople(int id, int room, int[] userIds, CancellationToken token) =>
        Finish(await albums.TagsAsync(User.UserId(), id, new PhotoTagsInput(userIds), token), room, "Tags saved");

    [HttpGet]
    public IActionResult ReportPhoto(int id, int room) => PartialView("_ReportPhoto", new ReportPhotoViewModel(id, room));

    [HttpPost]
    public async Task<IActionResult> ReportPhoto(int id, int room, PhotoReportInput report, CancellationToken token)
    {
        if (!ModelState.IsValid) return Invalid(room);
        return Finish(await albums.ReportAsync(User.UserId(), id, report, token), room, "Report submitted for review");
    }

    /// <summary>Back to the gallery with a short message. Someone else's album or photo answers 404.</summary>
    private IActionResult Finish(GalleryResult result, int room, string? success = null)
    {
        if (result.Status == StatusCodes.Status404NotFound) return NotFound();
        TempData["Toast"] = result.Message ?? success;
        return RedirectToAction(nameof(Gallery), new { id = room });
    }

    private IActionResult Invalid(int room)
    {
        TempData["Toast"] = ModelState.Values.SelectMany(value => value.Errors).First().ErrorMessage;
        return RedirectToAction(nameof(Gallery), new { id = room });
    }
}
