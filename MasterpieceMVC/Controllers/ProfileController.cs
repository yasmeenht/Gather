using MasterpieceMVC.Models.ViewModels.Account;
using MasterpieceMVC.Models.ViewModels.Memories;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Memories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The signed-in member's profile. Every action works on the member's own data only.</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ProfileController(ProfileService profile, ProfilePageService pages, AlbumService albums) : Controller
{
    private const long UploadLimit = 200 * 1024 * 1024;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken token)
    {
        var model = await pages.IndexAsync(User.UserId(), User.FullName(), token);
        if (model is null) return NotFound();
        model.JustAdded = TempData["PhotosAdded"] as int?;
        model.KeepDialog = TempData["KeepDialog"] is true;
        return View(model);
    }

    // ---------- name, picture and settings ----------

    [HttpGet]
    public async Task<IActionResult> Edit(CancellationToken token) =>
        await pages.EditAsync(User.UserId(), token) is { } model ? PartialView("_Edit", model) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Edit(EditProfileViewModel input, CancellationToken token)
    {
        if (!ModelState.IsValid) return Invalid();
        return Finish(await profile.EditAsync(User.UserId(), input, token), "Profile updated");
    }

    [HttpPost]
    public async Task<IActionResult> UploadPicture(IFormFile? file, CancellationToken token)
    {
        var (result, _) = await profile.UploadAvatarAsync(User.UserId(), file, token);
        return Finish(result, "Profile picture updated");
    }

    [HttpPost]
    public async Task<IActionResult> RemovePicture(CancellationToken token) =>
        Finish(await profile.DeleteAvatarAsync(User.UserId(), token));

    [HttpPost]
    public async Task<IActionResult> Setting(string setting, bool on, CancellationToken token) =>
        Finish(await profile.SetSettingAsync(User.UserId(), setting, on, token));

    // ---------- saved places ----------

    [HttpGet]
    public async Task<IActionResult> SavedPlaces(string? q, CancellationToken token)
    {
        var data = await profile.GetAsync(User.UserId(), token);
        if (data is null) return NotFound();
        var places = await profile.FindPlacesAsync(q, token);
        return PartialView("_SavedPlaces", new SavedPlacesViewModel(q, places, data.SavedPlaces.Select(place => place.Id).ToHashSet()));
    }

    [HttpPost]
    public async Task<IActionResult> SavePlace(int id, CancellationToken token) =>
        Finish(await profile.SavePlaceAsync(User.UserId(), id, token));

    [HttpPost]
    public async Task<IActionResult> RemovePlace(int id, CancellationToken token)
    {
        await profile.RemovePlaceAsync(User.UserId(), id, token);
        return RedirectToAction(nameof(Index));
    }

    // ---------- photos ----------

    [HttpGet]
    public IActionResult AddPhotos() => PartialView("_AddPhotos");

    /// <summary>Posts the chosen photos one after another and stops at the first problem.</summary>
    [HttpPost]
    [RequestSizeLimit(UploadLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
    public async Task<IActionResult> AddPhotos(List<NewPhotoInput> photos, CancellationToken token)
    {
        if (!ModelState.IsValid) return Invalid();
        var city = (await profile.GetAsync(User.UserId(), token))?.Profile.City;
        var added = 0;
        var result = new ProfileResult(StatusCodes.Status204NoContent);
        foreach (var photo in photos)
        {
            result = await profile.AddPostAsync(User.UserId(), new ProfilePhotoInput(photo.File, photo.Caption, city), token);
            if (result.Message is not null) break;
            added++;
        }
        TempData["PhotosAdded"] = added;
        return Finish(result, "Posted to your profile");
    }

    [HttpPost]
    public async Task<IActionResult> EditCaption(int id, ProfileCaptionInput input, CancellationToken token)
    {
        if (!ModelState.IsValid) return Invalid();
        return Finish(await profile.UpdateCaptionAsync(User.UserId(), id, input.Caption, token));
    }

    [HttpPost]
    public async Task<IActionResult> LikePhoto(int id, bool liked, CancellationToken token) =>
        await profile.SetPostLikeAsync(User.UserId(), id, liked, token) is null ? NotFound() : RedirectToAction(nameof(Index));

    [HttpPost]
    public async Task<IActionResult> DeletePhoto(int id, CancellationToken token) =>
        Finish(await profile.DeletePostAsync(User.UserId(), id, token), "Post deleted");

    // ---------- Gathers ----------

    [HttpGet]
    public async Task<IActionResult> Share(int id, CancellationToken token)
    {
        var galleries = (await albums.ListAsync(User.UserId(), null, token)).Where(album => !album.ReadOnly)
            .Select(album => new ShareGallery(album.Id, album.Name, album.Date)).ToList();
        return PartialView("_Share", new SharePostViewModel(id, galleries));
    }

    [HttpPost]
    public async Task<IActionResult> Share(int id, int album, CancellationToken token)
    {
        var result = await albums.ShareAsync(User.UserId(), album, new SharePhotoInput(id), token);
        return Finish(new ProfileResult(result.Status, result.Message), "Shared to the gallery");
    }

    /// <summary>The choice of a finished Gather to keep at the top of the profile.</summary>
    [HttpGet]
    public async Task<IActionResult> Pin(CancellationToken token)
    {
        var model = await pages.IndexAsync(User.UserId(), User.FullName(), token);
        if (model is null) return NotFound();
        var photos = (await albums.ListAsync(User.UserId(), null, token)).ToDictionary(album => album.RoomId, album => album.Photos.Length);
        return PartialView("_Pin", model.Gathers.Select(gather =>
            new PinChoice(gather.RoomId, gather.Name, gather.Date, photos.GetValueOrDefault(gather.RoomId), gather.Pinned)).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Pin(int id, bool on, CancellationToken token) =>
        Finish(await profile.PinAsync(User.UserId(), id, on, token), on ? "Pinned to your profile" : "Unpinned");

    /// <summary>Back to the profile with a short message. After a problem an open dialog stays open.</summary>
    private IActionResult Finish(ProfileResult result, string? success = null)
    {
        if (result.Message is null && result.Status == StatusCodes.Status404NotFound) return NotFound();
        if (result.Message is { } problem) return Refuse(problem);
        TempData["Toast"] = success;
        return RedirectToAction(nameof(Index));
    }

    private IActionResult Invalid() => Refuse(ModelState.Values.SelectMany(value => value.Errors).First().ErrorMessage);

    private IActionResult Refuse(string problem)
    {
        TempData["Toast"] = problem;
        TempData["KeepDialog"] = true;
        return RedirectToAction(nameof(Index));
    }
}
