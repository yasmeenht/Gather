using System.Security.Cryptography;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Gather stores an opaque room key, never the provider URL in a general room response.</summary>
public sealed class JitsiMeetings(IConfiguration configuration)
{
    // A reserved host keeps the stored key compatible with the existing HTTPS database constraint.
    private const string StorageOrigin = "https://jitsi.gather.invalid/";
    private const string Prefix = StorageOrigin + "gather-";

    public Uri? Origin { get; } = ReadOrigin(configuration["Jitsi:Origin"], configuration["App:PublicOrigin"]);
    public bool Ready => Origin is not null && configuration.GetValue<bool>("Jitsi:AccessPolicyVerified");

    public static string CreateKey() => Prefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));

    public static string JoinWindow(DateTime starts, DateTime now)
    {
        var untilStart = starts - now;
        return untilStart <= -TimeSpan.FromHours(24) ? "ended" : untilStart > TimeSpan.FromMinutes(15) ? "early" : "open";
    }

    public static bool IsManaged(string? key) => key?.StartsWith(Prefix, StringComparison.Ordinal) == true;

    public Uri? GetJoinUrl(string? key) => Ready && IsManaged(key) && key!.Length == Prefix.Length + 48 &&
        key.AsSpan(Prefix.Length).IndexOfAnyExcept("0123456789abcdef") < 0
            ? new Uri(Origin!, key[StorageOrigin.Length..]) : null;

    private static Uri? ReadOrigin(string? value, string? gatherOrigin)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !uri.IsWellFormedOriginalString() ||
            uri.Scheme != Uri.UriSchemeHttps || uri.HostNameType != UriHostNameType.Dns || uri.IsLoopback ||
            uri.Port <= 0 || uri.UserInfo.Length != 0 || uri.AbsolutePath != "/" || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            return null;

        var host = uri.IdnHost.TrimEnd('.');
        if (host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase) ||
            (Uri.TryCreate(gatherOrigin, UriKind.Absolute, out var gather) &&
                host.Equals(gather.IdnHost.TrimEnd('.'), StringComparison.OrdinalIgnoreCase)))
            return null;
        return host.Equals("meet.jit.si", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".jit.si", StringComparison.OrdinalIgnoreCase) ? null : uri;
    }
}
