using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MasterpieceMVC.Helpers;

/// <summary>
/// A dialog is only a piece of a page. When somebody opens its address directly, in a new tab or from the history,
/// the browser would show it without any design, so they go to the page that the dialog belongs to.
/// </summary>
public sealed class DialogNeedsPage : IResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        var request = context.HttpContext.Request;
        if (context.Result is not PartialViewResult || !HttpMethods.IsGet(request.Method) || request.Headers["Sec-Fetch-Mode"] != "navigate") return;

        var route = context.RouteData.Values;
        context.Result = (route["area"] as string, route["controller"] as string, route["action"] as string) switch
        {
            (null, "Workspace", "PublishChecklist") => new RedirectResult("/Workspace/Preview"),
            (null, "Workspace", _) => new RedirectResult("/Workspace"),
            (null, "Profile", _) => new RedirectResult("/Profile"),
            (null, "Partners", _) => new RedirectResult("/Partners"),
            (null, "Providers", _) => new RedirectResult("/#discover"),
            ("Admin", { } name, _) => new RedirectResult("/Admin/" + name),
            (null, "FinalPlan", _) when route["id"] is { } id => new RedirectResult($"/FinalPlan/Index/{id}"),
            _ => new RedirectResult("/start")
        };
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
