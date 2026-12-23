namespace MasterpieceMVC.Middleware;

/// <summary>Decides which addresses the public file server may answer.</summary>
internal static class PublicFiles
{
    // Partner photos under /uploads/hub always go through HubPhotosController's checks, old files included (G-06).
    internal static bool MayServe(PathString path) => !path.StartsWithSegments("/uploads/hub") && IsPlain(path.Value ?? "");

    // Windows opens the same file for "/uploads//hub", "/uploads\\hub" or "/uploads./hub". No real file needs such an address.
    private static bool IsPlain(string path) =>
        !path.Contains("//") && path.IndexOfAny(['\\', ':', '~']) < 0 &&
        !path.Split('/').Any(part => part.EndsWith('.') || part.EndsWith(' '));
}
