using Microsoft.AspNetCore.WebUtilities;

namespace MasterpieceMVC.Services.Email;

/// <summary>Only configured authorities may appear in outbound account and room links.</summary>
public sealed class PublicLinks
{
    public Uri Origin { get; }

    public PublicLinks(IConfiguration configuration, IHostEnvironment environment)
    {
        var value = configuration["App:PublicOrigin"]?.Trim();
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            !uri.IsWellFormedOriginalString() || uri.UserInfo.Length != 0 ||
            uri.AbsolutePath != "/" || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            uri.Port <= 0 || value!.Contains('@') ||
            (uri.Scheme != Uri.UriSchemeHttps &&
                !(environment.IsDevelopment() && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
            throw new InvalidOperationException("Set App:PublicOrigin to the public HTTPS origin. Development also permits loopback HTTP.");

        Origin = uri;
    }

    public string Reset(string email, string token) =>
        QueryHelpers.AddQueryString(new Uri(Origin, "/Account/Reset").AbsoluteUri,
            new Dictionary<string, string?> { ["email"] = email, ["token"] = token });

    public string Application() => new Uri(Origin, "/Partners/Status").AbsoluteUri;

    public string Invitation(int roomId) =>
        new Uri(Origin, $"/pages/room/room.html?room={roomId}").AbsoluteUri;
}
