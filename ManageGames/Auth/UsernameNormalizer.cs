using ManageGames.Helpers;
using Microsoft.AspNetCore.Identity;

namespace ManageGames.Auth;

/// <summary>
/// Identity looks users up by a normalized name (<see cref="CompactText"/>): ignoring case, spaces, invisible
/// characters and other ways of writing the same letters makes "Max", "max", "m ax" and the full-width "Ｍａｘ"
/// the same account, so nobody can register a look-alike of an existing name. Stored names are brought up to date
/// at startup (<see cref="Services.UserService.InitializeAsync"/>) when these rules change.
/// </summary>
public sealed class UsernameNormalizer : ILookupNormalizer
{
    public string? NormalizeName(string? name)
    {
        return name == null ? null : CompactText.Normalize(name);
    }

    public string? NormalizeEmail(string? email)
    {
        return email?.Trim().ToLowerInvariant();
    }
}
