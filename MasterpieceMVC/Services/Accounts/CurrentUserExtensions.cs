using System.Security.Claims;

namespace MasterpieceMVC.Services.Accounts;

/// <summary>The signed-in user's id, always read from the signed cookie, never from the request.</summary>
public static class CurrentUserExtensions
{
    public static int UserId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("The user is not signed in.");
}
