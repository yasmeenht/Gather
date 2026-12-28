using System.Security.Claims;

namespace MasterpieceMVC.Services.Accounts;

/// <summary>How the signed-in user's name is shown: full name, first name and initials.</summary>
public static class UserDisplay
{
    public const string FullNameClaim = "gather:full_name", BusinessClaim = "gather:business";

    /// <summary>A business account sees links to its workspace instead of the member pages. Only for menus, never for access.</summary>
    public static bool IsBusiness(this ClaimsPrincipal user) => user.HasClaim(BusinessClaim, "1");

    /// <summary>The full name, or the part of the email before the @ when no name is stored.</summary>
    public static string FullName(this ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true) return "";
        var name = user.FindFirstValue(FullNameClaim);
        if (!string.IsNullOrWhiteSpace(name)) return name;
        var email = user.FindFirstValue(ClaimTypes.Email) ?? user.Identity.Name ?? "";
        return email.Split('@')[0];
    }

    public static string FirstName(this ClaimsPrincipal user) =>
        user.FullName().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

    /// <summary>First letter of the first two words, upper case, the same rule the page scripts use.</summary>
    public static string Initials(this ClaimsPrincipal user) =>
        string.Concat(user.FullName()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(word => word.FirstOrDefault(char.IsLetterOrDigit))
                .Where(letter => letter != default)
                .Take(2))
            .ToUpperInvariant();
}
