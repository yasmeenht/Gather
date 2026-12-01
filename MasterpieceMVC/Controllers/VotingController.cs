using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Sealed voting.</summary>
public class VotingController : Controller
{
    [HttpGet("/pages/vote/vote.html")]
    public IActionResult Index() => View();
}
