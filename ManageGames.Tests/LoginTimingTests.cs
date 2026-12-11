using ManageGames.Models;
using ManageGames.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ManageGames.Tests;

/// <summary>The app's password hasher, counting how often it verifies a password: the work, and so the time, a login takes.</summary>
public sealed class CountingPasswordHasher(IOptions<PasswordHasherOptions> options) : IPasswordHasher<AppUser>
{
    private readonly PasswordHasher<AppUser> _hasher = new(options);
    private int _verifications;

    public int Verifications => Volatile.Read(ref _verifications);

    public string HashPassword(AppUser user, string password)
    {
        return _hasher.HashPassword(user, password);
    }

    public PasswordVerificationResult VerifyHashedPassword(AppUser user, string hashedPassword, string providedPassword)
    {
        Interlocked.Increment(ref _verifications);
        return _hasher.VerifyHashedPassword(user, hashedPassword, providedPassword);
    }
}

public sealed class CountingHasherFactory : ManageGamesFactory
{
    public CountingPasswordHasher Hasher => Services.GetRequiredService<CountingPasswordHasher>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<CountingPasswordHasher>();
            services.AddScoped<IPasswordHasher<AppUser>>(provider => provider.GetRequiredService<CountingPasswordHasher>());
        });
    }
}

/// <summary>Response times must not tell whether a username exists or an account is locked.</summary>
public sealed class LoginTimingTests(CountingHasherFactory factory) : IClassFixture<CountingHasherFactory>
{
    [Fact]
    public async Task EveryFailedLogin_VerifiesExactlyOnePassword()
    {
        var user = await factory.CreateUserAsync();
        var browser = factory.CreateBrowser();

        // The fifth attempt locks the account, the later ones find it locked.
        for (var attempt = 1; attempt <= 7; attempt++)
        {
            var before = factory.Hasher.Verifications;
            Browser.AssertRedirect(await browser.LoginAsync(user.Username, $"wrong-password-{attempt}"), "/");
            var verifications = factory.Hasher.Verifications - before;
            Assert.True(verifications == 1, $"Attempt {attempt} verified {verifications} passwords.");
        }

        var beforeUnknown = factory.Hasher.Verifications;
        Browser.AssertRedirect(await browser.LoginAsync("nobody-" + Guid.NewGuid().ToString("N"), "wrong-password"), "/");
        Assert.Equal(1, factory.Hasher.Verifications - beforeUnknown);
    }
}
