using System.Security.Claims;
using MasterpieceMVC.Controllers;
using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Tests;

/// <summary>SYNC-05: the Gather logo sends each person to their own home and never signs them out.</summary>
public class LogoStartTests
{
    private static string Target(ClaimsPrincipal user)
    {
        // Start() uses neither the database nor the environment.
        var controller = new HomeController(null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } }
        };
        return Assert.IsType<LocalRedirectResult>(controller.Start()).Url;
    }

    private static ClaimsPrincipal SignedIn(params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "1") };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    [Fact]
    public void Signed_out_goes_to_the_homepage() =>
        Assert.Equal("/pages/home/home.html", Target(new ClaimsPrincipal(new ClaimsIdentity())));

    [Fact]
    public void Member_goes_to_the_dashboard() =>
        Assert.Equal("/pages/dashboard/dashboard.html", Target(SignedIn()));

    [Fact]
    public void Admin_goes_to_the_admin_dashboard() =>
        Assert.Equal("/pages/admin/dashboard/dashboard.html", Target(SignedIn(AppRoles.Admin)));
}
