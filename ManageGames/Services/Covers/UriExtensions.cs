namespace ManageGames.Services.Covers;

/// <summary>The check every source's <see cref="ICoverProvider.IsOwnImage"/> starts with.</summary>
public static class UriExtensions
{
    /// <summary>An absolute HTTPS address on the default port, the only kind of address images are fetched from.</summary>
    public static bool IsHttpsOnDefaultPort(this Uri url)
    {
        return url.IsAbsoluteUri && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort;
    }
}
