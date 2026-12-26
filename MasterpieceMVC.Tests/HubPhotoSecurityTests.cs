using System.Security.Claims;
using MasterpieceMVC.Controllers;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Memories;
using Microsoft.Extensions.Logging.Abstractions;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public sealed class HubPhotoSecurityTests : IDisposable
{
    private readonly PlanningScenario s = new();
    private readonly MailEnvironment env = new("Development");
    private readonly Partner partner;
    private readonly HubPhotosController controller;
    private readonly string file = Guid.NewGuid().ToString("N") + ".jpg";
    private string Url => "/uploads/hub/" + file;

    public HubPhotoSecurityTests()
    {
        env.WebRootPath = Path.Combine(env.ContentRootPath, "wwwroot");
        var today = PartnerVisibility.AmmanToday();
        partner = new Partner
        {
            OwnerId = Member, PartnerType = "restaurant", Application = new PartnerApplication { Status = "approved" },
            PartnerSubscriptions = [new PartnerSubscription { Status = "active", StartsOn = today, EndsOn = today }]
        };
        s.Db.Partners.Add(partner);
        s.Db.SaveChanges();
        controller = new HubPhotosController(s.Db, env);
    }

    private async Task<IActionResult> Read(string key, int? viewer = null, bool admin = false)
    {
        var http = new DefaultHttpContext();
        if (viewer != null) http.User = RequestOf(viewer.Value).User;
        if (admin) ((ClaimsIdentity)http.User.Identity!).AddClaim(new Claim(ClaimTypes.Role, AppRoles.Admin));
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        var result = await controller.Photo(key, default);
        Assert.Equal("private, no-store", http.Response.Headers.CacheControl.ToString());
        return result;
    }

    [Fact]
    public async Task DraftUploadIsPrivateUntilPublishedAndBecomesPrivateAgainWhenPaused()
    {
        var hub = new HubService(s.Db, null!, null!, null!, env, null!);
        using var bytes = new MemoryStream(PhotoPrivacyTests.SmallPhoto);
        var input = new HubPhotoInput { Photo = new FormFile(bytes, 0, bytes.Length, "photo", "test.jpg"), Caption = "Draft" };
        Assert.Equal(RoomOutcome.Ok, (await hub.PhotoAsync(partner, null, input, default)).Outcome);
        await s.Db.SaveChangesAsync();
        var url = await s.Db.GalleryPhotos.Select(p => p.Url).SingleAsync();
        string key = Path.GetFileName(url!);
        Assert.False(File.Exists(Path.Combine(env.WebRootPath, "uploads", "hub", key)));
        Assert.IsType<NotFoundResult>(await Read(key));
        Assert.IsType<NotFoundResult>(await Read(key, Manager));
        Assert.IsType<NotFoundResult>(await Read(key, Manager, true));
        Assert.IsType<PhysicalFileResult>(await Read(key, Member));
        await AdministratorSettingsTests.MakeAdminAsync(s, Third);
        Assert.IsType<PhysicalFileResult>(await Read(key, Third, true));
        await s.Db.Partners.ExecuteUpdateAsync(u => u.SetProperty(p => p.IsPublished, true));
        var response = Assert.IsType<PhysicalFileResult>(await Read(key));
        Assert.True(File.Exists(response.FileName));
        Assert.Equal("image/jpeg", response.ContentType);
        await s.Db.Partners.ExecuteUpdateAsync(u => u.SetProperty(p => p.IsPublished, false));
        Assert.IsType<NotFoundResult>(await Read(key));
        Assert.IsType<NotFoundResult>(await Read("../" + key, Member));
    }

    [Fact]
    public async Task LegacyStorageAlsoRequiresPermissionWhenRoutedThroughTheController()
    {
        var legacy = Directory.CreateDirectory(Path.Combine(env.WebRootPath, "uploads", "hub"));
        await File.WriteAllBytesAsync(Path.Combine(legacy.FullName, file), [0xff, 0xd8, 0xff]);
        s.Db.GalleryPhotos.Add(new GalleryPhoto { Url = Url, PartnerId = partner.Id });
        await s.Db.SaveChangesAsync();
        Assert.IsType<NotFoundResult>(await Read(file));
        Assert.IsType<PhysicalFileResult>(await Read(file, Member));

        var target = Directory.CreateDirectory(HubService.PhotoDirectory(env));
        var ready = Assert.Single(await LegacyHubPhotos.PrepareAsync(s.Db, legacy.FullName, target.FullName, false, default));
        Assert.Equal("ready", ready.Status);
        Assert.Empty(target.GetFiles());
        var copied = Assert.Single(await LegacyHubPhotos.PrepareAsync(s.Db, legacy.FullName, target.FullName, true, default));
        var verified = Assert.Single(await LegacyHubPhotos.PrepareAsync(s.Db, legacy.FullName, target.FullName, false, default));
        Assert.Equal("alreadyCopied", verified.Status);
        Assert.Equal("copied", copied.Status);
        Assert.True(File.Exists(Path.Combine(legacy.FullName, file)));
        Assert.IsType<NotFoundResult>(await Read(file, Manager));
        var protectedFile = Assert.IsType<PhysicalFileResult>(await Read(file, Member));
        Assert.Equal(Path.Combine(target.FullName, file), protectedFile.FileName);
    }

    [Fact]
    public async Task AvatarEndpointEnforcesAudienceAndModerationForRealStoredFile()
    {
        var photos = new PhotoService(env, NullLogger<PhotoService>.Instance);
        using var bytes = new MemoryStream(PhotoPrivacyTests.SmallPhoto);
        var stored = await photos.StoreAvatarAsync(
            new FormFile(bytes, 0, bytes.Length, "avatar", "avatar.jpg"), Manager, 1, default);
        Assert.NotNull(stored.Photo);
        await s.Db.Users.Where(user => user.Id == Manager)
            .ExecuteUpdateAsync(update => update.SetProperty(user => user.AvatarUrl, "/media/avatars/1?v=1"));
        var media = new MediaController(s.Db, photos, env);
        async Task<IActionResult> Avatar(int viewer, bool admin = false)
        {
            var context = new DefaultHttpContext { User = RequestOf(viewer).User };
            if (admin) ((ClaimsIdentity)context.User.Identity!).AddClaim(new Claim(ClaimTypes.Role, AppRoles.Admin));
            media.ControllerContext = new ControllerContext { HttpContext = context };
            var result = await media.Avatar(Manager, default);
            if (result is PhysicalFileResult) Assert.Equal("private, no-store", context.Response.Headers.CacheControl.ToString());
            return result;
        }
        Assert.IsType<PhysicalFileResult>(await Avatar(Manager));
        Assert.IsType<PhysicalFileResult>(await Avatar(Member));
        await s.Db.RoomMembers.Where(row => row.UserId == Third)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "invited"));
        Assert.IsType<PhysicalFileResult>(await Avatar(Third));
        await s.Db.RoomMembers.Where(row => row.UserId == Third)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, "revoked"));
        Assert.IsType<NotFoundResult>(await Avatar(Third));
        Assert.IsType<NotFoundResult>(await Avatar(Third, admin: true));
        await AdministratorSettingsTests.MakeAdminAsync(s, Third);
        Assert.IsType<PhysicalFileResult>(await Avatar(Third, admin: true));
    }

    [Theory]
    [InlineData("menu")]
    [InlineData("package")]
    [InlineData("past")]
    public async Task PublicationAlsoChecksTheSpecificItemAndSubscription(string kind)
    {
        partner.IsPublished = true;
        var directory = Directory.CreateDirectory(Path.Combine(env.ContentRootPath, "App_Data", "photos", "hub"));
        await File.WriteAllBytesAsync(Path.Combine(directory.FullName, file), [0xff, 0xd8, 0xff]);
        Assert.IsType<NotFoundResult>(await Read(file, Member));
        if (kind == "menu")
            s.Db.Listings.Add(new Listing { PartnerId = partner.Id, Kind = "menu_item",
                MenuItem = new MenuItem { PartnerId = partner.Id, PhotoUrl = Url } });
        else if (kind == "package")
            s.Db.EventPackages.Add(new EventPackage { PartnerId = partner.Id, GalleryPhotos = [new GalleryPhoto { Url = Url }] });
        else
            s.Db.PartnerEvents.Add(new PartnerEvent { PartnerId = partner.Id, GalleryPhotos = [new GalleryPhoto { Url = Url }] });
        await s.Db.SaveChangesAsync();
        Assert.IsType<PhysicalFileResult>(await Read(file));
        if (kind == "menu")
            await s.Db.Listings.ExecuteUpdateAsync(u => u.SetProperty(p => p.Moderation, "hidden"));
        if (kind == "package")
            await s.Db.EventPackages.ExecuteUpdateAsync(u => u.SetProperty(p => p.IsHidden, true));
        if (kind != "past") Assert.IsType<NotFoundResult>(await Read(file));
        await s.Db.PartnerSubscriptions.ExecuteUpdateAsync(u => u.SetProperty(p => p.EndsOn, PartnerVisibility.AmmanToday().AddDays(-1)));
        Assert.IsType<NotFoundResult>(await Read(file));
        Assert.IsType<PhysicalFileResult>(await Read(file, Member));
    }

    [Fact]
    public async Task SharedGalleryAndMenuPhotoRequiresOneOwnerAcrossEveryUse()
    {
        s.Db.GalleryPhotos.Add(new GalleryPhoto { Url = Url, PartnerId = partner.Id });
        s.Db.Listings.Add(new Listing { PartnerId = partner.Id, Kind = "menu_item",
            MenuItem = new MenuItem { PartnerId = partner.Id, PhotoUrl = Url } });
        await s.Db.SaveChangesAsync();
        Assert.Equal(partner.Id, (await LegacyHubPhotos.OwnerAsync(s.Db, file, default))!.PartnerId);
        s.Db.GalleryPhotos.Add(new GalleryPhoto { Url = Url, PartnerId = partner.Id + 1 });
        await s.Db.SaveChangesAsync();
        Assert.Null(await LegacyHubPhotos.OwnerAsync(s.Db, file, default));
    }

    [Fact]
    public async Task MenuCannotClaimAnotherUploadByCopyingItsUrl()
    {
        var category = new MenuCategory { PartnerId = partner.Id, Name = "Lunch" };
        s.Db.MenuCategories.Add(category);
        await s.Db.SaveChangesAsync();
        var menu = new ListingService(s.Db);
        var input = new MenuItemInput(category.Id, "Soup", null, 5, Url, false, false);
        Assert.Equal(RoomOutcome.Invalid, (await menu.CreateMenuItemAsync(partner.Id, Member, input, default)).Outcome);
        Assert.Equal(RoomOutcome.Ok, (await menu.CreateMenuItemAsync(partner.Id, Member, input, default, Url)).Outcome);
    }

    public void Dispose()
    {
        s.Dispose();
        if (Directory.Exists(env.ContentRootPath)) Directory.Delete(env.ContentRootPath, recursive: true);
    }
}
