using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using ManageGames.Auth;
using ManageGames.Data;
using ManageGames.Helpers;
using ManageGames.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ManageGames.Services;

public enum DeleteUserResult
{
    Deleted,
    NotFound,
    CannotDeleteSelf,
}

public sealed record UserListItem(Guid Id, string UserName, bool IsAdmin, bool MustChangePassword, DateTime CreatedAt);

/// <summary>User administration, the first-start setup and password recovery, on top of ASP.NET Core Identity.</summary>
public sealed class UserService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    RoleManager<IdentityRole<Guid>> roleManager,
    SessionService sessions,
    IOperatorConsole console,
    ILogger<UserService> logger)
{
    private const string DefaultAdminUsername = "admin";
    // Characters for generated passwords; look-alikes (0/O, 1/l/I) are left out.
    [SuppressMessage("Security", "S2068", Justification = "The characters generated passwords are made of, not a password.")]
    private const string PasswordAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
    private const int GeneratedPasswordLength = 20;

    // Any number, as long as it is the same for every instance of the app (see InitializeAsync).
    private const long SetupLockKey = 0x4D61_6E61_6765;

    /// <summary>
    /// The setup at every start: brings the stored lookup names up to date (see
    /// <see cref="UsernameNormalizer"/>), creates the admin role and, on an empty database, the first admin.
    /// Without a configured password, the first admin gets a random one-time password, printed to the console;
    /// it has to be changed at the first login. Holds a database lock meanwhile, so several instances starting at
    /// once can't create two admins.
    /// </summary>
    public async Task InitializeAsync(string? adminUsername, string? adminPassword)
    {
        // The lock belongs to the database session, so it needs one connection throughout; should the app
        // crash, the lock ends with the connection.
        await db.Database.OpenConnectionAsync();
        try
        {
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_lock({SetupLockKey})");
            try
            {
                await UpdateNormalizedUserNamesAsync();
                await EnsureInitialAdminAsync(adminUsername, adminPassword);
            }
            finally
            {
                // Closing only returns the connection to the pool, which keeps the session and its lock.
                await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({SetupLockKey})");
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    /// <summary>
    /// Recovery for when nobody can log in anymore, e.g. because the only admin forgot their password
    /// (<c>reset-password &lt;username&gt;</c> on the command line). Gives the account a random one-time
    /// password and prints it to the console; like an admin's reset, it lifts a lockout, ends all sessions and
    /// the user has to choose a new password at the next login. Returns null when the user doesn't exist.
    /// </summary>
    public async Task<string?> ResetToOneTimePasswordAsync(string username)
    {
        var user = await userManager.FindByNameAsync(username);
        if (user == null)
        {
            logger.PasswordResetUserNotFound(username);
            return null;
        }

        var (result, oneTimePassword) = await WithOneTimePasswordAsync(password => ResetPasswordAsync(user, password));
        result.ThrowIfFailed("Resetting the password failed");
        logger.OneTimePasswordIssued(user.UserName!);
        console.WriteLine($"The one-time password of '{user.UserName}' is '{oneTimePassword}'. It has to be replaced at the next login.");
        return oneTimePassword;
    }

    private async Task EnsureInitialAdminAsync(string? configuredUsername, string? configuredPassword)
    {
        if (!await roleManager.RoleExistsAsync(Roles.Admin))
        {
            await roleManager.CreateAsync(new IdentityRole<Guid>(Roles.Admin)).ThrowIfFailedAsync("Creating the admin role failed");
        }
        if (await db.Users.AnyAsync())
        {
            return;
        }

        var username = string.IsNullOrWhiteSpace(configuredUsername) ? DefaultAdminUsername : configuredUsername;
        if (!string.IsNullOrEmpty(configuredPassword))
        {
            await CreateUserAsync(username, configuredPassword, isAdmin: true, mustChangePassword: false)
                .ThrowIfFailedAsync("Seed:AdminPassword is not accepted");
            return;
        }

        var (result, oneTimePassword) = await WithOneTimePasswordAsync(
            password => CreateUserAsync(username, password, isAdmin: true, mustChangePassword: true));
        result.ThrowIfFailed("Creating the initial admin failed");
        logger.InitialAdminCreated(username);
        console.WriteLine($"Created the initial admin account '{username}' with the one-time password '{oneTimePassword}'. You will be asked to choose your own password after logging in.");
    }

    // Accounts whose stored lookup name was made by older normalization rules couldn't log in anymore. A name that
    // now counts as another account's stays as it was, for an admin to delete one of the two.
    private async Task UpdateNormalizedUserNamesAsync()
    {
        var users = await db.Users.Select(u => new { u.Id, u.UserName, u.NormalizedUserName }).ToListAsync();
        foreach (var outdated in users.Where(u => !string.Equals(u.NormalizedUserName, userManager.NormalizeName(u.UserName), StringComparison.Ordinal)))
        {
            var user = await userManager.FindByIdAsync(outdated.Id.ToString());
            if (user == null)
            {
                continue;
            }

            // Saving normalizes the name again; Identity refuses it when another account has that name.
            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                // Nothing of this user may be saved later along with something else.
                db.ChangeTracker.Clear();
                logger.UsernameNotUpdated(outdated.UserName!, string.Join(" ", result.Errors.Select(e => e.Description)));
            }
        }
    }

    public Task<IdentityResult> CreateUserAsync(string username, string password, bool isAdmin, bool mustChangePassword)
    {
        // Names of invisible characters only would all count as the same, empty name (see UsernameNormalizer).
        if (CompactText.Normalize(username).Length == 0)
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = nameof(IdentityErrorDescriber.InvalidUserName),
                Description = "The username needs at least one visible character.",
            }));
        }
        // The form checks this too; the initial admin's name comes from the configuration.
        if (ControlCharacters.AnyIn(username))
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = nameof(IdentityErrorDescriber.InvalidUserName),
                Description = "The username can't contain tabs, line breaks or other control characters.",
            }));
        }

        // Retries after transient connection failures must repeat the whole transaction.
        return db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            var user = new AppUser { UserName = username.Trim(), MustChangePassword = mustChangePassword };

            // Creating the account and granting the role succeed or fail together.
            await using var transaction = await db.Database.BeginTransactionAsync();
            IdentityResult result;
            try
            {
                result = await userManager.CreateAsync(user, password);
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Identity checks for duplicates first, but a concurrent request can still take the name
                // before the insert; the unique index then rejects it.
                db.ChangeTracker.Clear();
                return IdentityResult.Failed(userManager.ErrorDescriber.DuplicateUserName(user.UserName));
            }
            if (result.Succeeded && isAdmin)
            {
                result = await userManager.AddToRoleAsync(user, Roles.Admin);
            }
            if (result.Succeeded)
            {
                await transaction.CommitAsync();
            }
            return result;
        });
    }

    /// <summary>
    /// Sets a temporary password chosen by an admin; the user has to replace it at the next login.
    /// Also lifts a lockout and signs the user out everywhere.
    /// </summary>
    public async Task<IdentityResult> ResetPasswordAsync(AppUser user, string temporaryPassword)
    {
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        // Saved together with the password, in one update: the temporary password never works without having
        // to be replaced.
        var before = (user.MustChangePassword, user.LockoutEnd, user.AccessFailedCount);
        (user.MustChangePassword, user.LockoutEnd, user.AccessFailedCount) = (true, null, 0);
        var result = await userManager.ResetPasswordAsync(user, token, temporaryPassword);
        if (!result.Succeeded)
        {
            // Nothing was saved, and nothing else saving the user later may store these.
            (user.MustChangePassword, user.LockoutEnd, user.AccessFailedCount) = before;
            return result;
        }

        await sessions.EndAllAsync(user.Id);
        return result;
    }

    public async Task<(DeleteUserResult Result, string? Username)> DeleteUserAsync(Guid userId, Guid actingUserId)
    {
        // Admins can't delete their own account, which also guarantees that one admin always remains.
        if (userId == actingUserId)
        {
            return (DeleteUserResult.CannotDeleteSelf, null);
        }

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            return (DeleteUserResult.NotFound, null);
        }

        // Their games and sessions are deleted along with them (cascading foreign keys).
        await userManager.DeleteAsync(user).ThrowIfFailedAsync("Deleting the user failed");
        return (DeleteUserResult.Deleted, user.UserName);
    }

    public Task<AppUser?> GetUserAsync(Guid userId)
    {
        return userManager.FindByIdAsync(userId.ToString());
    }

    public async Task<IReadOnlyList<UserListItem>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        var adminRole = roleManager.NormalizeKey(Roles.Admin);
        // One query for only the listed columns, never the password hashes.
        return await db.Users
            .OrderBy(u => u.UserName)
            .Select(u => new UserListItem(
                u.Id,
                u.UserName!,
                db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.NormalizedName == adminRole)),
                u.MustChangePassword,
                u.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    // Generates random passwords until one passes the password rules (a random one is rarely guessable).
    private static async Task<(IdentityResult Result, string Password)> WithOneTimePasswordAsync(Func<string, Task<IdentityResult>> apply)
    {
        while (true)
        {
            var password = RandomNumberGenerator.GetString(PasswordAlphabet, GeneratedPasswordLength);
            var result = await apply(password);
            if (!result.Errors.Any(e => e.Code == CommonPasswordValidator.ErrorCode))
            {
                return (result, password);
            }
        }
    }
}
