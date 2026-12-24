using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Old ".html" admin addresses lead to the new pages for good (301). The rest of the address is kept, for example "?tab=directory".</summary>
public class OldAddressesController : AdminControllerBase
{
    [HttpGet("/pages/admin/index.html")]
    [HttpGet("/pages/admin/dashboard/dashboard.html")]
    public IActionResult Dashboard() => To("/Admin");

    [HttpGet("/pages/admin/users/users.html")]
    public IActionResult Users() => To("/Admin/Users");

    [HttpGet("/pages/admin/rooms/rooms.html")]
    public IActionResult Rooms() => To("/Admin/Rooms");

    [HttpGet("/pages/admin/places/places.html")]
    public IActionResult Places() => To("/Admin/Places");

    [HttpGet("/pages/admin/reports/reports.html")]
    public IActionResult Reports() => To("/Admin/Reports");

    [HttpGet("/pages/admin/partners/partners.html")]
    public IActionResult Partners() => To("/Admin/Partners");

    [HttpGet("/pages/admin/statistics/statistics.html")]
    public IActionResult Statistics() => To("/Admin/Statistics");

    [HttpGet("/pages/admin/settings/settings.html")]
    public IActionResult Settings() => To("/Admin/Settings");

    private IActionResult To(string page) => RedirectPermanent(QueryHelpers.AddQueryString(page, Request.Query));
}
