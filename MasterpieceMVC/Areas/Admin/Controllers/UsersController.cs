using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Member accounts.</summary>
public class UsersController : AdminControllerBase
{
    [HttpGet("/pages/admin/users/users.html")]
    public IActionResult Index() => View();
}
