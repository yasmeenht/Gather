using MasterpieceMVC.Models.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Error pages. The original status code is kept.</summary>
[IgnoreAntiforgeryToken]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public class ErrorController : Controller
{
    [Route("/error/{code:int}")]
    public IActionResult Status(int code)
    {
        if (code is < 400 or > 599) code = StatusCodes.Status404NotFound;
        Response.StatusCode = code;
        return View("Status", ErrorPageViewModel.For(code, User));
    }

    [Route("/error")]
    public IActionResult ServerError() => Status(StatusCodes.Status500InternalServerError);

    [HttpGet("/404.html")]
    [HttpGet("/pages/404/404.html")]
    public IActionResult MissingPage() => Status(StatusCodes.Status404NotFound);
}
