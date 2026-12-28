using System.Security.Claims;
using MasterpieceMVC.Services.Accounts;

namespace MasterpieceMVC.Models.ViewModels.Shared;

/// <summary>One look for every error page. The links depend on the account, so nobody is offered a page they cannot open.</summary>
public sealed record ErrorPageViewModel(int Code, string Hand, string Title, string Text, string? Link, string? LinkText)
{
    public static ErrorPageViewModel For(int code, ClaimsPrincipal user)
    {
        var admin = user.IsInRole(AppRoles.Admin);
        var business = !admin && user.IsBusiness();
        var (link, linkText) = user.Identity?.IsAuthenticated != true ? ("/Account/Login", "Log in")
            : admin ? ("/Admin/Dashboard", "Admin dashboard") : business ? ("/Workspace/Overview", "Open your workspace") : ("/start", "Open dashboard");
        var (hand, title, text) = code switch
        {
            StatusCodes.Status404NotFound => ("looks like this plan fell through…", "Sorry, this page doesn’t exist.", "The link may be old, or it belongs to a Gather you are not part of."),
            StatusCodes.Status403Forbidden when admin => ("wrong door…", "This page is for personal accounts.", "You are signed in as an administrator. Gathers, profiles and partner applications need a personal account."),
            StatusCodes.Status403Forbidden when business => ("wrong door…", "This page is for personal accounts.", "You are signed in with a business account. To plan or join a Gather, log in with a personal account."),
            StatusCodes.Status403Forbidden => ("wrong door…", "You can’t open this page.", "Your account does not have access to it."),
            StatusCodes.Status400BadRequest => ("let’s try that again…", "That didn’t go through.", "The page may have been open for a long time. Go back, refresh it and try once more."),
            StatusCodes.Status429TooManyRequests => ("one moment…", "That was a lot at once.", "Please wait a little, then try again."),
            StatusCodes.Status503ServiceUnavailable => ("back very soon…", "Gather is down for maintenance.", "We’re making a few improvements. Your rooms and plans are safe. Please try again in a few minutes."),
            >= 500 => ("this plan hit a problem…", "Something went wrong.", "It is our fault, not yours. Nothing you saved before is lost."),
            _ => ("this plan hit a problem…", "That didn’t work.", "Please go back and try again.")
        };
        if (code == StatusCodes.Status503ServiceUnavailable) (link, linkText) = ("/Account/Login", "Admin sign in");
        return new(code, hand, title, text, link, linkText);
    }
}
