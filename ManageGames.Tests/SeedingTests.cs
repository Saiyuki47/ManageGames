using System.Text.RegularExpressions;
using ManageGames.Services;
using ManageGames.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ManageGames.Tests;

/// <summary>Starts the app like a fresh install: no admin password is configured.</summary>
public sealed class FreshInstallFactory : ManageGamesFactory
{
    protected override string? SeedAdminPassword => null;
}

public sealed class SeedingTests(FreshInstallFactory factory) : IClassFixture<FreshInstallFactory>
{
    [Fact]
    public async Task FreshInstall_PrintsAOneTimeAdminPassword_ThatMustBeChanged()
    {
        var admin = factory.Query(db => db.Users.Single());
        Assert.True(factory.Query(db => db.UserRoles.Any(r => r.UserId == admin.Id)));
        Assert.True(admin.MustChangePassword);

        var line = Assert.Single(factory.ConsoleOutput.Lines, l => l.Contains("one-time password", StringComparison.Ordinal));
        var password = Regex.Match(line, "one-time password '([^']+)'").Groups[1].Value;
        Assert.NotEmpty(password);
        // The log says where to find it, but never contains it: logs are collected and kept elsewhere.
        Assert.Contains(factory.Logs.Messages, m => m.Contains("printed to the console", StringComparison.Ordinal));
        Assert.DoesNotContain(factory.Logs.Messages, m => m.Contains(password, StringComparison.Ordinal));
        var browser = await factory.SignInAsync(ManageGamesFactory.AdminUsername, password);

        Browser.AssertRedirect(await browser.GetAsync("/Games"), "/Account/ChangePassword");
    }
}

/// <summary>The setup at every start (<see cref="UserService.InitializeAsync"/>), run again on the test's database.</summary>
public sealed class StartupSetupTests(ManageGamesFactory factory) : IClassFixture<ManageGamesFactory>
{
    [Fact]
    public async Task Setup_BringsOutdatedLookupNamesUpToDate()
    {
        var user = await factory.CreateUserAsync();
        var userId = factory.UserId(user.Username);
        // As older rules might have stored it; the account can't be found by its name then.
        factory.Query(db => db.Users.Where(u => u.Id == userId)
            .ExecuteUpdate(s => s.SetProperty(u => u.NormalizedUserName, "outdated-" + user.Username)));
        Browser.AssertRedirect(await factory.CreateBrowser().LoginAsync(user.Username, user.Password), "/");

        await InitializeAsync();

        Assert.Equal(user.Username, factory.Query(db => db.Users.Single(u => u.Id == userId).NormalizedUserName));
        await factory.SignInAsync(user);
    }

    [Fact]
    public async Task Setup_KeepsANameThatNowLooksLikeAnotherAccounts_AndLogsIt()
    {
        var original = await factory.CreateUserAsync();
        var other = await factory.CreateUserAsync();
        var otherId = factory.UserId(other.Username);
        // An account created while full-width letters still counted as different ones.
        var lookAlike = TestText.ToFullWidth(original.Username);
        factory.Query(db => db.Users.Where(u => u.Id == otherId)
            .ExecuteUpdate(s => s.SetProperty(u => u.UserName, lookAlike).SetProperty(u => u.NormalizedUserName, lookAlike)));

        await InitializeAsync();

        Assert.Equal(lookAlike, factory.Query(db => db.Users.Single(u => u.Id == otherId).NormalizedUserName));
        Assert.Contains(factory.Logs.Messages, m => m.Contains($"'{lookAlike}'", StringComparison.Ordinal)
            && m.Contains("delete one of the two", StringComparison.Ordinal));
        await factory.SignInAsync(original);
    }

    private Task<bool> InitializeAsync()
    {
        return factory.WithServiceAsync<UserService, bool>(async users =>
        {
            await users.InitializeAsync(ManageGamesFactory.AdminUsername, ManageGamesFactory.AdminPassword);
            return true;
        });
    }
}

/// <summary>Several instances of the app starting at once on an empty database.</summary>
public sealed class ParallelStartTests(ManageGamesFactory factory) : IClassFixture<ManageGamesFactory>
{
    [Fact]
    public async Task Setup_CreatesExactlyOneAdmin_WhenSeveralInstancesStartAtOnce()
    {
        factory.Query(db => db.Users.ExecuteDelete() + db.Roles.ExecuteDelete());

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
            factory.WithServiceAsync<UserService, bool>(async users =>
            {
                await users.InitializeAsync(ManageGamesFactory.AdminUsername, ManageGamesFactory.AdminPassword);
                return true;
            }))));

        Assert.Equal(1, factory.Query(db => db.Users.Count()));
        Assert.Equal(1, factory.Query(db => db.Roles.Count()));
        Assert.Equal(1, factory.Query(db => db.UserRoles.Count()));
        await factory.SignInAsAdminAsync();
    }
}
