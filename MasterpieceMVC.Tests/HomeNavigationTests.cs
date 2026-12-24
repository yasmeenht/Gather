using System.Security.Claims;
using MasterpieceMVC.Controllers;
using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;

namespace MasterpieceMVC.Tests;

/// <summary>SYNC-05: the Gather logo sends each person to their own home. C03: the classic homepage is Development-only.</summary>
public class HomeNavigationTests
{
    private static string Target(ClaimsPrincipal user)
    {
        // Start() uses neither the database nor the environment.
        var controller = new HomeController(null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } }
        };
        var target = Assert.IsType<RedirectToActionResult>(controller.Start());
        return string.Join("/", new[] { target.RouteValues?["area"], target.ControllerName, target.ActionName }.Where(part => part is not null));
    }

    private static ClaimsPrincipal SignedIn(params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "1") };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    [Fact]
    public void Signed_out_goes_to_the_homepage() =>
        Assert.Equal("Index", Target(new ClaimsPrincipal(new ClaimsIdentity())));

    [Fact]
    public void Member_goes_to_the_dashboard() =>
        Assert.Equal("Dashboard/Index", Target(SignedIn()));

    [Fact]
    public void Admin_goes_to_the_admin_dashboard() =>
        Assert.Equal("Admin/Dashboard/Index", Target(SignedIn(AppRoles.Admin)));

    private sealed class FakeEnvironment(string name) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Gather";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Fact]
    public void Classic_homepage_is_hidden_outside_Development() =>
        Assert.IsType<NotFoundResult>(new HomeController(null!, new FakeEnvironment("Production")).Classic());

    [Fact]
    public void Classic_homepage_opens_in_Development() =>
        Assert.IsType<ViewResult>(new HomeController(null!, new FakeEnvironment("Development")).Classic());
}
