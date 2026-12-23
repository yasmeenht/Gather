using MasterpieceMVC.Middleware;
using Microsoft.AspNetCore.Http;

namespace MasterpieceMVC.Tests;

public class PublicFilesTests
{
    [Theory]
    [InlineData("/uploads/hub/a.jpg")]
    [InlineData("/Uploads/HUB/a.jpg")]
    [InlineData("/uploads//hub/a.jpg")]
    [InlineData("//uploads/hub/a.jpg")]
    [InlineData("/uploads/hub\\a.jpg")]
    [InlineData("/uploads\\hub/a.jpg")]
    [InlineData("/assets\\..\\uploads\\hub\\a.jpg")]
    [InlineData("/uploads./hub/a.jpg")]
    [InlineData("/uploads /hub/a.jpg")]
    [InlineData("/UPLOAD~1/hub/a.jpg")]
    [InlineData("/uploads/hub::$INDEX_ALLOCATION/a.jpg")]
    public void PartnerPhotosNeverComeFromThePublicFileServer(string path) => Assert.False(PublicFiles.MayServe(new PathString(path)));

    [Theory]
    [InlineData("/")]
    [InlineData("/favicon.ico")]
    [InlineData("/assets/app-nav.css")]
    [InlineData("/pages/room/room.css")]
    public void NormalFilesAreServed(string path) => Assert.True(PublicFiles.MayServe(new PathString(path)));
}
