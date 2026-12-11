using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using ManageGames.Models;
using Microsoft.AspNetCore.Identity;

namespace ManageGames.Services;

public enum LoginResult
{
    Succeeded,
    Failed,
    LockedOut,
}

/// <summary>How a login went, with the account's username as stored; null when no account has that name.</summary>
public sealed record LoginAttempt(LoginResult Result, string? Username);

/// <summary>The signed-in user's own account: logging in and out, changing the password.</summary>
public sealed class AccountService(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    SessionService sessions)
{
    // Verifying against this hash when no password check happens (unknown user, locked account) makes
    // that failure take as long as a wrong password, so response times don't reveal which usernames
    // exist. Identity's own sign-in returns early in these cases.
    private static string? _timingDummyHash;

    public async Task<LoginAttempt> PasswordSignInAsync(string? username, string? password)
    {
        password ??= string.Empty;
        var user = string.IsNullOrWhiteSpace(username) ? null : await userManager.FindByNameAsync(username);
        if (user == null)
        {
            SpendHashingTime(password);
            return new LoginAttempt(LoginResult.Failed, null);
        }

        // Counts failures per account: after too many, the account is locked for a while. Identity checks the
        // password only if the account isn't locked yet; the attempt that locks it was checked already.
        var wasLockedOut = await userManager.IsLockedOutAsync(user);
        var result = await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            if (wasLockedOut)
            {
                SpendHashingTime(password);
            }
            return new LoginAttempt(LoginResult.LockedOut, user.UserName);
        }
        if (!result.Succeeded)
        {
            return new LoginAttempt(LoginResult.Failed, user.UserName);
        }

        await signInManager.SignInAsync(user, isPersistent: false);
        return new LoginAttempt(LoginResult.Succeeded, user.UserName);
    }

    /// <summary>Signs out this browser only; the user's other devices stay signed in.</summary>
    public Task SignOutAsync()
    {
        return signInManager.SignOutAsync();
    }

    /// <summary>
    /// Changes the signed-in user's password. On success every other session ends and this browser
    /// continues with a new session.
    /// </summary>
    public async Task<IdentityResult> ChangePasswordAsync(ClaimsPrincipal principal, string currentPassword, string newPassword)
    {
        var user = await userManager.GetUserAsync(principal);
        if (user == null)
        {
            return IdentityResult.Failed(userManager.ErrorDescriber.PasswordMismatch());
        }

        // Saved together with the new password, in one update.
        var mustChangePassword = user.MustChangePassword;
        user.MustChangePassword = false;
        var result = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            // Nothing was saved, and nothing else saving the user later may store it.
            user.MustChangePassword = mustChangePassword;
            return result;
        }

        await sessions.EndAllAsync(user.Id);
        await signInManager.SignInAsync(user, isPersistent: false);
        return result;
    }

    [SuppressMessage("Major Code Smell", "S2696", Justification = "Every instance shares the hasher configuration, so a concurrent first write stores the same kind of hash.")]
    private void SpendHashingTime(string password)
    {
        var dummy = new AppUser();
        _timingDummyHash ??= userManager.PasswordHasher.HashPassword(dummy, "timing-dummy");
        userManager.PasswordHasher.VerifyHashedPassword(dummy, _timingDummyHash, password);
    }
}
