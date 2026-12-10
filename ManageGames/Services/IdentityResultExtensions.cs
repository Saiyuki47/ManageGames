using Microsoft.AspNetCore.Identity;

namespace ManageGames.Services;

/// <summary>
/// For Identity operations that only fail when something is wrong with the data or the database, such as saving
/// a user who was changed concurrently: the failure becomes an exception instead of going unnoticed.
/// </summary>
public static class IdentityResultExtensions
{
    public static void ThrowIfFailed(this IdentityResult result, string message)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"{message}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
        }
    }

    public static async Task ThrowIfFailedAsync(this Task<IdentityResult> operation, string message)
    {
        (await operation).ThrowIfFailed(message);
    }
}
