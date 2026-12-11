using System.Net;
using ManageGames.Tests.Infrastructure;

namespace ManageGames.Tests;

public sealed class LowCoverLimitFactory : ManageGamesFactory
{
    protected override int CoverPermitLimit => 3;

    protected override int CoverPreviewPermitLimit => 5;
}

/// <summary>Searches, choices and uploads of covers, and the preview images, are limited per user.</summary>
public sealed class CoverRateLimitTests(LowCoverLimitFactory factory) : IClassFixture<LowCoverLimitFactory>
{
    [Fact]
    public async Task CoverSearchesAndUploads_AreThrottledPerUser()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameAsync(browser);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync($"/Covers/Edit/{gameId}")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await browser.GetAsync($"/Covers/Edit/{gameId}")).StatusCode);
        var upload = await browser.UploadFileAsync($"/Games/Edit/{gameId}", $"/Covers/Upload/{gameId}", TestImages.Png, "cover.png");
        Assert.Equal(HttpStatusCode.TooManyRequests, upload.StatusCode);
        Assert.Contains("Too many requests", await upload.Content.ReadAsStringAsync());
        Assert.False(factory.Query(db => db.GameCovers.Any(c => c.GameId == gameId)));

        // Other users are not affected.
        var other = await factory.SignInAsync(await factory.CreateUserAsync());
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync($"/Covers/Edit/{await AddGameAsync(other)}")).StatusCode);
    }

    [Fact]
    public async Task CoverPreviews_AreThrottledPerUser()
    {
        // No cover source is set up here, so every address is refused; the limit counts the requests all the same.
        const string Preview = "/Covers/Preview?url=https%3A%2F%2Fimages.example.test%2Fa.png";
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await browser.GetAsync(Preview)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await browser.GetAsync(Preview)).StatusCode);

        var other = await factory.SignInAsync(await factory.CreateUserAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await other.GetAsync(Preview)).StatusCode);
    }

    private async Task<int> AddGameAsync(HttpClient browser)
    {
        var name = ManageGamesFactory.Unique("Throttled");
        await browser.AddGameAsync(name);
        return factory.GameId(name);
    }
}
