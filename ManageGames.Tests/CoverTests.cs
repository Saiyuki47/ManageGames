using System.Net;
using ManageGames.Models;
using ManageGames.Services;
using ManageGames.Services.Covers;
using ManageGames.Tests.Infrastructure;
using ManageGames.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ManageGames.Tests;

public sealed class CoverTests(CoverFactory factory) : IClassFixture<CoverFactory>
{
    private FakeCoverProvider Provider => factory.Provider;

    [Fact]
    public async Task AddGame_FindsTheCover_AndTheListShowsIt()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Odyssey");
        Provider.Returns(name, Provider.Candidate(name));

        Browser.AssertRedirect(await browser.AddGameAsync(name), "/Games");

        var gameId = factory.GameId(name);
        var cover = Cover(gameId);
        Assert.NotNull(cover);
        Assert.Equal((FakeCoverProvider.DefaultName, "image/png"), (cover.Source, cover.ContentType));
        Assert.Contains($"/Covers/Thumbnail/{gameId}?v={cover.Version:N}", await browser.GetPageAsync("/Games"));

        var image = await browser.GetAsync($"/Covers/Image/{gameId}?v={cover.Version:N}");
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal(TestImages.Png, await image.Content.ReadAsByteArrayAsync());
        var caching = image.Headers.CacheControl!;
        Assert.True(caching.Private);
        Assert.Equal(TimeSpan.FromDays(365), caching.MaxAge);
        Assert.Contains(caching.Extensions, e => e.Name == "immutable");
    }

    [Fact]
    public async Task CoverImage_WithoutTheCurrentVersion_IsRevalidated()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithCoverAsync(browser);

        var image = await browser.GetAsync($"/Covers/Image/{gameId}?v=outdated");

        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.True(image.Headers.CacheControl is { Private: true, NoCache: true, MaxAge: null });
        Assert.Equal($"\"{Cover(gameId)!.Version:N}\"", image.Headers.ETag?.Tag);
    }

    [Fact]
    public async Task AddGame_StoresNoCover_WithoutAGoodMatch()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Lonely");
        Provider.Returns(name, Provider.Candidate("Something completely different"));

        Browser.AssertRedirect(await browser.AddGameAsync(name), "/Games");

        Assert.Null(Cover(factory.GameId(name)));
        Assert.Contains("cover-placeholder", await browser.GetPageAsync("/Games"));
    }

    [Fact]
    public async Task AddGame_IgnoresCoversForAnotherConsole()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Tetris");
        Provider.Returns(name, Provider.Candidate(name, "tetris.png", "Game Boy"));

        await browser.AddGameAsync(name, consoleId: ConsoleId("Nintendo Switch"));

        Assert.Null(Cover(factory.GameId(name)));
    }

    [Fact]
    public async Task AddGame_StillSavesTheGame_WhenTheSourceFails()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Offline");
        Provider.Fails(name, new HttpRequestException("down"));

        Browser.AssertRedirect(await browser.AddGameAsync(name), "/Games");

        Assert.Null(Cover(factory.GameId(name)));
    }

    [Fact]
    public async Task AddGame_StillSavesTheGame_WhenTheImageDownloadBreaksOff()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Interrupted");
        Provider.Returns(name, Provider.Candidate(name));
        var previous = factory.Web.Respond;
        factory.Web.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BrokenStream(TestImages.Png)) };
        try
        {
            Browser.AssertRedirect(await browser.AddGameAsync(name), "/Games");
        }
        finally
        {
            factory.Web.Respond = previous;
        }

        Assert.Null(Cover(factory.GameId(name)));
    }

    [Fact]
    public async Task AutomaticSearch_NeverReplacesAChosenOrUploadedCover()
    {
        var user = await factory.CreateUserAsync();
        var browser = await factory.SignInAsync(user);
        var gameId = await AddGameWithoutCoverAsync(browser);
        await browser.UploadFileAsync($"/Games/Edit/{gameId}", $"/Covers/Upload/{gameId}", TestImages.Jpeg, "mine.jpg");
        var uploaded = Cover(gameId)!;

        // Like a search that was still running when the user uploaded their cover.
        var stored = await factory.WithServiceAsync<CoverService, bool>(s =>
            s.SetCoverAsync(gameId, factory.UserId(user.Username), CoverImage.FromBytes(TestImages.Png)!, Provider.Name, isAutomatic: true));

        Assert.False(stored);
        var cover = Cover(gameId)!;
        Assert.Equal((uploaded.Version, GameCover.UploadSource, false), (cover.Version, cover.Source, cover.IsAutomatic));
    }

    [Fact]
    public async Task EditGame_SearchesAgain_WhenTheTitleChanges()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Typo");
        await browser.AddGameAsync(name);
        var gameId = factory.GameId(name);
        var corrected = ManageGamesFactory.Unique("Fixed");
        Provider.Returns(corrected, Provider.Candidate(corrected));

        Browser.AssertRedirect(await SaveGameAsync(browser, gameId, name), "/Games");
        // Unchanged title: no new search.
        Assert.Null(Cover(gameId));
        Assert.Equal(1, Provider.Searches.Count(s => s == name));

        Browser.AssertRedirect(await SaveGameAsync(browser, gameId, corrected), "/Games");
        Assert.NotNull(Cover(gameId));
    }

    [Fact]
    public async Task EditPage_ShowsTheCoverAndItsSource()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithCoverAsync(browser);

        var page = await browser.GetPageAsync($"/Games/Edit/{gameId}");

        Assert.Contains($"/Covers/Image/{gameId}?v=", page);
        Assert.Contains($"Cover from {FakeCoverProvider.DefaultName}.", page);
        Assert.Contains("Remove cover", page);
    }

    [Fact]
    public async Task CoverPicker_ShowsTheResults_AndStoresTheChosenOne()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Metroid");
        await browser.AddGameAsync(name);
        var gameId = factory.GameId(name);
        var other = ManageGamesFactory.Unique("Prime");
        Provider.Returns(other, Provider.Candidate(other, "first.png", "Wii"), Provider.Candidate(other, "second.png"));

        var page = await browser.GetPageAsync($"/Covers/Edit/{gameId}?query={other}");
        Assert.Contains($"value=\"{other}\"", page);
        Assert.Contains(WebUtility.HtmlEncode($"/Covers/Preview?url={Uri.EscapeDataString($"https://{Provider.ImageHost}/thumb/first.png")}"), page);
        Assert.Contains($"https://{Provider.ImageHost}/second.png", page);
        // Razor encodes the middle dot.
        Assert.Contains("2017 &#xB7; Wii", page);

        var choose = await browser.SubmitFormAsync($"/Covers/Edit/{gameId}", $"/Covers/Choose/{gameId}", new Dictionary<string, string>
        {
            ["provider"] = Provider.Name,
            ["imageUrl"] = $"https://{Provider.ImageHost}/second.png",
        });

        Browser.AssertRedirect(choose, $"/Games/Edit/{gameId}");
        Assert.Equal(FakeCoverProvider.DefaultName, Cover(gameId)?.Source);
        Assert.Contains(factory.Web.Requests, r => r.Url.AbsolutePath == "/second.png");
    }

    [Fact]
    public async Task CoverPicker_SearchesForTheTitle_ByDefault()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Default");
        await browser.AddGameAsync(name);

        var page = await browser.GetPageAsync($"/Covers/Edit/{factory.GameId(name)}");

        Assert.Contains($"value=\"{name}\"", page);
        Assert.Contains("No covers found", page);
        Assert.Equal(2, Provider.Searches.Count(s => s == name));
    }

    [Fact]
    public async Task CoverPicker_ReportsFailingSources()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Down");
        await browser.AddGameAsync(name);
        Provider.Fails(name, new HttpRequestException("down"));

        var page = await browser.GetPageAsync($"/Covers/Edit/{factory.GameId(name)}");

        Assert.Contains($"{FakeCoverProvider.DefaultName} could not be reached", page);
    }

    [Fact]
    public async Task Choose_RefusesImagesFromAnywhereElse()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Crafted");
        await browser.AddGameAsync(name);
        var gameId = factory.GameId(name);

        foreach (var (provider, url) in new[]
        {
            (Provider.Name, "https://internal.example.test/secret.png"),
            (Provider.Name, "http://localhost:5432/"),
            (Provider.Name, "not a url"),
            ("Unknown", $"https://{Provider.ImageHost}/a.png"),
        })
        {
            var response = await browser.SubmitFormAsync("/Games", $"/Covers/Choose/{gameId}", new Dictionary<string, string>
            {
                ["provider"] = provider,
                ["imageUrl"] = url,
            });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.Null(Cover(gameId));
        Assert.DoesNotContain(factory.Web.Requests, r => r.Url.Host != Provider.ImageHost);
    }

    [Fact]
    public async Task Choose_ReportsImagesThatCannotBeDownloaded()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Gone");
        await browser.AddGameAsync(name);
        var gameId = factory.GameId(name);
        var previous = factory.Web.Respond;
        factory.Web.Respond = _ => FakeWeb.Status(HttpStatusCode.NotFound);
        try
        {
            var response = await browser.SubmitFormAsync("/Games", $"/Covers/Choose/{gameId}", new Dictionary<string, string>
            {
                ["provider"] = Provider.Name,
                ["imageUrl"] = $"https://{Provider.ImageHost}/gone.png",
            });

            Browser.AssertRedirect(response, $"/Covers/Edit/{gameId}");
            Assert.Null(Cover(gameId));
        }
        finally
        {
            factory.Web.Respond = previous;
        }
    }

    [Fact]
    public async Task Upload_StoresTheImage()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Homebrew");
        await browser.AddGameAsync(name);
        var gameId = factory.GameId(name);

        var response = await browser.UploadFileAsync($"/Games/Edit/{gameId}", $"/Covers/Upload/{gameId}", TestImages.Jpeg, "photo.png");

        Browser.AssertRedirect(response, $"/Games/Edit/{gameId}");
        var cover = Cover(gameId);
        Assert.Equal((GameCover.UploadSource, "image/jpeg"), (cover?.Source, cover?.ContentType));
        Assert.Contains("Uploaded by you.", await browser.GetPageAsync($"/Games/Edit/{gameId}"));
    }

    [Fact]
    public async Task Upload_RejectsFilesThatAreNoImages()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Script");
        await browser.AddGameAsync(name);
        var gameId = factory.GameId(name);

        var svg = await browser.UploadFileAsync($"/Games/Edit/{gameId}", $"/Covers/Upload/{gameId}",
            "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray(), "cover.png");
        var empty = await browser.UploadFileAsync($"/Games/Edit/{gameId}", $"/Covers/Upload/{gameId}", [], "empty.png");

        Browser.AssertRedirect(svg, $"/Games/Edit/{gameId}");
        Browser.AssertRedirect(empty, $"/Games/Edit/{gameId}");
        Assert.Null(Cover(gameId));
        Assert.Contains("Please choose a JPEG, PNG, WebP or GIF image", await browser.GetPageAsync($"/Games/Edit/{gameId}"));
    }

    [Fact]
    public async Task Upload_RefusesFilesOverTheLimit_WithAnExplanation()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithoutCoverAsync(browser);
        var editPage = $"/Games/Edit/{gameId}";

        // Just over the limit: the request is small enough to be read, and the app explains.
        byte[] justOver = [.. TestImages.Png, .. new byte[CoverImage.MaxBytes + 1 - TestImages.Png.Length]];
        Browser.AssertRedirect(await browser.UploadFileAsync(editPage, $"/Covers/Upload/{gameId}", justOver, "big.png"), editPage);
        Assert.Contains($"at most {CoverImage.MaxMegabytes} MB", await browser.GetPageAsync(editPage));

        // Far over it: refused before anything reads it.
        var huge = await browser.UploadFileAsync(editPage, $"/Covers/Upload/{gameId}", new byte[3 * CoverImage.MaxBytes], "huge.png");
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, huge.StatusCode);
        Assert.Contains("File too large", await huge.Content.ReadAsStringAsync());

        Assert.Null(Cover(gameId));
        // The browser checks the size before uploading.
        Assert.Contains($"data-max-bytes=\"{CoverImage.MaxBytes}\"", await browser.GetPageAsync(editPage));
    }

    [Fact]
    public async Task Upload_ReplacesAnExistingCover()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithCoverAsync(browser);
        var before = Cover(gameId)!;

        await browser.UploadFileAsync($"/Games/Edit/{gameId}", $"/Covers/Upload/{gameId}", TestImages.Jpeg, "new.jpg");

        var after = Cover(gameId)!;
        Assert.NotEqual(before.Version, after.Version);
        Assert.Equal(TestImages.Jpeg, after.Data);
        Assert.Equal(before.CreatedAt, after.CreatedAt);
    }

    [Fact]
    public async Task Remove_DeletesTheCover()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithCoverAsync(browser);

        Browser.AssertRedirect(await browser.SubmitFormAsync($"/Games/Edit/{gameId}", $"/Covers/Remove/{gameId}"), $"/Games/Edit/{gameId}");

        Assert.Null(Cover(gameId));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/Covers/Image/{gameId}")).StatusCode);
    }

    [Fact]
    public async Task DeletingTheGame_DeletesItsCover()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithCoverAsync(browser);

        await browser.SubmitFormAsync("/Games", $"/Games/Delete/{gameId}");

        Assert.False(factory.Query(db => db.GameCovers.Any(c => c.GameId == gameId)));
    }

    [Fact]
    public async Task Covers_StayInvisibleAndUntouchable_ForOtherUsers()
    {
        var owner = await factory.SignInAsync(await factory.CreateUserAsync());
        var intruder = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithCoverAsync(owner);
        var version = Cover(gameId)!.Version;

        var image = await intruder.GetAsync($"/Covers/Image/{gameId}");
        var picker = await intruder.GetAsync($"/Covers/Edit/{gameId}");
        var choose = await intruder.SubmitFormAsync("/Games", $"/Covers/Choose/{gameId}", new Dictionary<string, string>
        {
            ["provider"] = Provider.Name,
            ["imageUrl"] = $"https://{Provider.ImageHost}/intruder.png",
        });
        var upload = await intruder.UploadFileAsync("/Games", $"/Covers/Upload/{gameId}", TestImages.Jpeg, "x.jpg");
        var remove = await intruder.SubmitFormAsync("/Games", $"/Covers/Remove/{gameId}");

        Assert.Equal(HttpStatusCode.NotFound, image.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, picker.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, choose.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, upload.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, remove.StatusCode);
        Assert.Equal(version, Cover(gameId)?.Version);
        Assert.DoesNotContain(factory.Web.Requests, r => r.Url.AbsolutePath == "/intruder.png");
    }

    [Fact]
    public async Task Covers_NeedASignedInUser()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithCoverAsync(browser);
        var anonymous = factory.CreateBrowser();

        Assert.True(Browser.IsRedirect(await anonymous.GetAsync($"/Covers/Image/{gameId}")));
        Assert.True(Browser.IsRedirect(await anonymous.GetAsync($"/Covers/Preview?url=https://{Provider.ImageHost}/a.png")));
    }

    [Fact]
    public async Task Preview_PassesThroughTheSourcesImagesOnly()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());

        var preview = await browser.GetAsync($"/Covers/Preview?url={Uri.EscapeDataString($"https://{Provider.ImageHost}/thumb/a.png")}");
        var foreign = await browser.GetAsync($"/Covers/Preview?url={Uri.EscapeDataString("https://internal.example.test/a.png")}");
        var missing = await browser.GetAsync("/Covers/Preview");

        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal("image/png", preview.Content.Headers.ContentType?.MediaType);
        Assert.Equal(TestImages.Png, await preview.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.DoesNotContain(factory.Web.Requests, r => r.Url.Host == "internal.example.test");
    }

    [Fact]
    public async Task Preview_AnswersNotFound_WhenTheImageIsGone()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var url = $"/Covers/Preview?url={Uri.EscapeDataString($"https://{Provider.ImageHost}/gone.png")}";
        var previous = factory.Web.Respond;
        factory.Web.Respond = _ => FakeWeb.Status(HttpStatusCode.NotFound);
        try
        {
            var preview = await browser.GetAsync(url);

            Assert.Equal(HttpStatusCode.NotFound, preview.StatusCode);
        }
        finally
        {
            factory.Web.Respond = previous;
        }

        // Failures aren't remembered: once the source has the image again, it is shown.
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Preview_FetchesEachImageOnlyOnce()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var otherBrowser = await factory.SignInAsync(await factory.CreateUserAsync());
        var image = $"https://{Provider.ImageHost}/thumb/{ManageGamesFactory.Unique("cached")}.png";
        var url = $"/Covers/Preview?url={Uri.EscapeDataString(image)}";

        var first = await browser.GetAsync(url);
        var again = await browser.GetAsync(url);
        var other = await otherBrowser.GetAsync(url);

        Assert.All([first, again, other], response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(TestImages.Png, await other.Content.ReadAsByteArrayAsync());
        Assert.Single(factory.Web.Requests, r => r.Url.AbsoluteUri == image);
    }

    [Fact]
    public async Task CoverPicker_ShortensOverlongSearches()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithoutCoverAsync(browser);
        var query = ManageGamesFactory.Unique("Long") + new string('x', 300);

        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync($"/Covers/Edit/{gameId}?query={query}")).StatusCode);

        Assert.Contains(query[..FieldLimits.NameMaxLength], Provider.Searches);
        Assert.DoesNotContain(query, Provider.Searches);
    }

    [Fact]
    public async Task ScrapeCovers_SearchesTheUsersGamesWithoutCover()
    {
        var user = await factory.CreateUserAsync();
        var other = await factory.CreateUserAsync();
        var browser = await factory.SignInAsync(user);
        var otherBrowser = await factory.SignInAsync(other);
        var withCover = await AddGameWithCoverAsync(browser);
        var coverVersion = Cover(withCover)!.Version;
        var first = ManageGamesFactory.Unique("Old one");
        var second = ManageGamesFactory.Unique("Old two");
        var othersGame = ManageGamesFactory.Unique("Not mine");
        await browser.AddGameAsync(first);
        await browser.AddGameAsync(second);
        await otherBrowser.AddGameAsync(othersGame);
        // Found now, e.g. because the credentials were added in the meantime.
        Provider.Returns(first, Provider.Candidate(first));
        Provider.Returns(othersGame, Provider.Candidate(othersGame));

        var succeeded = await factory.WithServiceAsync<CoverService, bool>(s => s.ScrapeCoversAsync(user.Username.ToUpperInvariant(), refresh: false, TimeSpan.Zero));

        Assert.True(succeeded);
        Assert.NotNull(Cover(factory.GameId(first)));
        Assert.Null(Cover(factory.GameId(second)));
        Assert.Null(Cover(factory.GameId(othersGame)));
        Assert.Equal(coverVersion, Cover(withCover)?.Version);

        // Without a username: everybody's games.
        Assert.True(await factory.WithServiceAsync<CoverService, bool>(s => s.ScrapeCoversAsync(null, refresh: false, TimeSpan.Zero)));
        Assert.NotNull(Cover(factory.GameId(othersGame)));
    }

    [Fact]
    public async Task ScrapeCovers_Fails_ForUnknownUsers()
    {
        Assert.False(await factory.WithServiceAsync<CoverService, bool>(s => s.ScrapeCoversAsync("nobody-" + Guid.NewGuid(), refresh: false, TimeSpan.Zero)));
    }

    [Fact]
    public async Task Thumbnail_IsASmallWebpVersionOfTheCover()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithoutCoverAsync(browser);
        var original = TestImages.Create(600, 900);
        await browser.UploadFileAsync($"/Games/Edit/{gameId}", $"/Covers/Upload/{gameId}", original, "cover.png");
        var cover = Cover(gameId)!;

        var response = await browser.GetAsync($"/Covers/Thumbnail/{gameId}?v={cover.Version:N}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        var thumbnail = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(cover.Thumbnail, thumbnail);
        Assert.True(thumbnail.Length * 5 < original.Length);
        Assert.Equal(TimeSpan.FromDays(365), response.Headers.CacheControl?.MaxAge);
    }

    [Fact]
    public async Task Thumbnail_FallsBackToTheFullImage_WhenItCannotBeScaledDown()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithoutCoverAsync(browser);
        await browser.UploadFileAsync($"/Games/Edit/{gameId}", $"/Covers/Upload/{gameId}", TestImages.Jpeg, "broken.jpg");

        var response = await browser.GetAsync($"/Covers/Thumbnail/{gameId}");

        Assert.Equal(Array.Empty<byte>(), Cover(gameId)!.Thumbnail);
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(TestImages.Jpeg, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Thumbnail_IsInvisibleForOtherUsers()
    {
        var owner = await factory.SignInAsync(await factory.CreateUserAsync());
        var intruder = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithCoverAsync(owner);

        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/Covers/Thumbnail/{gameId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/Covers/Thumbnail/{gameId}")).StatusCode);
    }

    [Fact]
    public async Task MissingThumbnails_AreCreatedLater()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithoutCoverAsync(browser);
        await browser.UploadFileAsync($"/Games/Edit/{gameId}", $"/Covers/Upload/{gameId}", TestImages.Create(300, 450), "cover.png");
        var version = Cover(gameId)!.Version;
        factory.Query(db => db.GameCovers.Where(c => c.GameId == gameId).ExecuteUpdate(s => s.SetProperty(c => c.Thumbnail, (byte[]?)null)));

        var created = await factory.WithServiceAsync<CoverService, int>(s => s.CreateMissingThumbnailsAsync());

        Assert.True(created >= 1);
        var cover = Cover(gameId)!;
        Assert.NotEmpty(cover.Thumbnail!);
        Assert.Equal(version, cover.Version);
        Assert.Equal(0, await factory.WithServiceAsync<CoverService, int>(s => s.CreateMissingThumbnailsAsync()));
    }

    [Fact]
    public async Task OnlyCoversOfTheAutomaticSearch_AreMarkedAutomatic()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var automatic = await AddGameWithCoverAsync(browser);
        var uploaded = await AddGameWithCoverAsync(browser);
        var chosen = await AddGameWithCoverAsync(browser);

        await browser.UploadFileAsync($"/Games/Edit/{uploaded}", $"/Covers/Upload/{uploaded}", TestImages.Jpeg, "mine.jpg");
        await browser.SubmitFormAsync("/Games", $"/Covers/Choose/{chosen}", new Dictionary<string, string>
        {
            ["provider"] = Provider.Name,
            ["imageUrl"] = $"https://{Provider.ImageHost}/picked.png",
        });

        Assert.True(Cover(automatic)!.IsAutomatic);
        Assert.False(Cover(uploaded)!.IsAutomatic);
        Assert.False(Cover(chosen)!.IsAutomatic);
    }

    [Fact]
    public async Task Refresh_ReplacesAutomaticCovers_WithOnesOfAPreferredRegion()
    {
        var user = await factory.CreateUserAsync();
        var browser = await factory.SignInAsync(user);
        var american = await AddGameWithCoverAsync(browser);
        var uploaded = await AddGameWithCoverAsync(browser);
        var noRegional = await AddGameWithCoverAsync(browser);
        await browser.UploadFileAsync($"/Games/Edit/{uploaded}", $"/Covers/Upload/{uploaded}", TestImages.Jpeg, "mine.jpg");
        var before = new[] { american, uploaded, noRegional }.ToDictionary(id => id, id => Cover(id)!.Version);
        var names = factory.Query(db => db.Games.Where(g => before.Keys.Contains(g.Id)).ToDictionary(g => g.Id, g => g.Name));
        Provider.Returns(names[american], Provider.RegionalCandidate(names[american], "eu", "european.png"));
        Provider.Returns(names[uploaded], Provider.RegionalCandidate(names[uploaded], "de", "german.png"));
        Provider.Returns(names[noRegional], Provider.RegionalCandidate(names[noRegional], "us", "american.png"));

        Assert.True(await factory.WithServiceAsync<CoverService, bool>(s => s.ScrapeCoversAsync(user.Username, refresh: false, TimeSpan.Zero)));
        Assert.Equal(before[american], Cover(american)!.Version);

        Assert.True(await factory.WithServiceAsync<CoverService, bool>(s => s.ScrapeCoversAsync(user.Username, refresh: true, TimeSpan.Zero)));
        Assert.NotEqual(before[american], Cover(american)!.Version);
        Assert.True(Cover(american)!.IsAutomatic);
        Assert.Equal(before[uploaded], Cover(uploaded)!.Version);
        Assert.Equal(before[noRegional], Cover(noRegional)!.Version);
        Assert.DoesNotContain(factory.Web.Requests, r => r.Url.AbsolutePath == "/german.png");
    }

    [Fact]
    public async Task CoverPicker_ShowsTheRegion_AndKeepsSourceCredentialsOutOfThePage()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var gameId = await AddGameWithoutCoverAsync(browser);
        var search = ManageGamesFactory.Unique("Regional");
        Provider.Returns(search, Provider.RegionalCandidate(search, "eu", "regional.png"));
        Provider.DownloadKey = "source-secret";
        try
        {
            var page = await browser.GetPageAsync($"/Covers/Edit/{gameId}?query={search}");
            var choose = await browser.SubmitFormAsync($"/Covers/Edit/{gameId}?query={search}", $"/Covers/Choose/{gameId}", new Dictionary<string, string>
            {
                ["provider"] = Provider.Name,
                ["imageUrl"] = $"https://{Provider.ImageHost}/regional.png",
            });

            Assert.Contains($"{Provider.Name} &#xB7; EU", page);
            Assert.DoesNotContain("source-secret", page);
            Browser.AssertRedirect(choose, $"/Games/Edit/{gameId}");
            Assert.Contains(factory.Web.Requests, r => r.Url.PathAndQuery == "/regional.png?key=source-secret");
        }
        finally
        {
            Provider.DownloadKey = null;
        }
    }

    private async Task<int> AddGameWithoutCoverAsync(HttpClient browser)
    {
        var name = ManageGamesFactory.Unique("Bare");
        await browser.AddGameAsync(name);
        return factory.GameId(name);
    }

    private async Task<int> AddGameWithCoverAsync(HttpClient browser)
    {
        var name = ManageGamesFactory.Unique("Covered");
        Provider.Returns(name, Provider.Candidate(name));
        await browser.AddGameAsync(name);
        var gameId = factory.GameId(name);
        Assert.NotNull(Cover(gameId));
        return gameId;
    }

    private static Task<HttpResponseMessage> SaveGameAsync(HttpClient browser, int gameId, string name)
    {
        return browser.SubmitFormAsync($"/Games/Edit/{gameId}", $"/Games/Edit/{gameId}", new Dictionary<string, string>
        {
            ["Name"] = name,
            ["Copies"] = "1",
            ["IsOnWishlist"] = "false",
        });
    }

    private GameCover? Cover(int gameId)
    {
        return factory.Query(db => db.GameCovers.SingleOrDefault(c => c.GameId == gameId));
    }

    private int ConsoleId(string name)
    {
        return factory.Query(db => db.Consoles.Single(c => c.Name == name).Id);
    }
}

/// <summary>An installation without any cover credentials: everything works, only the search is unavailable.</summary>
public sealed class CoverWithoutSourcesTests(ManageGamesFactory factory) : IClassFixture<ManageGamesFactory>
{
    [Fact]
    public async Task CoverPicker_ExplainsThatNoSourceIsSetUp()
    {
        var browser = await factory.SignInAsync(await factory.CreateUserAsync());
        var name = ManageGamesFactory.Unique("Unsearched");
        Browser.AssertRedirect(await browser.AddGameAsync(name), "/Games");

        var page = await browser.GetPageAsync($"/Covers/Edit/{factory.GameId(name)}");

        Assert.Contains("No cover source is set up yet", page);
        Assert.False(factory.Query(db => db.GameCovers.Any()));
    }

    [Fact]
    public async Task ScrapeCovers_Fails_WithoutSources()
    {
        Assert.False(await factory.WithServiceAsync<CoverService, bool>(s => s.ScrapeCoversAsync(null, refresh: false, TimeSpan.Zero)));
    }
}
