using System.Security.Claims;

namespace MasterpieceMVC.Services.Accounts;

/// <summary>The signed-in user's id, always read from the signed cookie, never from the request.</summary>
public static class CurrentUserExtensions
{
    public static int UserId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new InvalidOperationException("The user is not signed in.");

    // New at every start and never saved. Without it nobody can find the address behind a visitor by trying all addresses.
    private static readonly byte[] VisitorKey = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);

    /// <summary>The same text for the same browser, to count a visitor once. It cannot be turned back into an address.</summary>
    public static string Visitor(this HttpContext context) => Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(VisitorKey,
        System.Text.Encoding.UTF8.GetBytes($"{context.Connection.RemoteIpAddress}|{context.Request.Headers.UserAgent}")));
}
