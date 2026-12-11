namespace ManageGames.Auth;

public static class RateLimitPolicies
{
    /// <summary>Throttles login attempts per client IP to slow down password guessing.</summary>
    public const string Login = "login";

    /// <summary>Throttles password changes per user, since they check the current password.</summary>
    public const string PasswordChange = "password-change";

    /// <summary>
    /// Throttles cover searches, choices and uploads per user: each asks the cover sources, downloads or converts
    /// an image, and the sources limit how often the app may ask them.
    /// </summary>
    public const string Covers = "covers";

    /// <summary>Throttles the preview images of the cover selection page per user; a page shows dozens of them.</summary>
    public const string CoverPreviews = "cover-previews";
}
