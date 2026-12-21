using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>
/// Shared by every admin controller, so access rules are written once: only administrators.
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
[TypeFilter<CurrentAdminFilter>]
public abstract class AdminControllerBase : Controller;
