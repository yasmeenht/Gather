using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>
/// Shared by every admin controller, so access rules are written once.
/// When real sign-in works, add [Authorize(Roles = AppRoles.Admin)] here.
/// </summary>
[Area("Admin")]
public abstract class AdminControllerBase : Controller;
