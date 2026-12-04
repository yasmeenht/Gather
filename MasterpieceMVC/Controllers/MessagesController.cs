using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Conversations between a group and a partner.</summary>
[Authorize]
public class MessagesController : Controller
{
    [HttpGet("/pages/messages/messages.html")]
    public IActionResult Index() => View();
}
