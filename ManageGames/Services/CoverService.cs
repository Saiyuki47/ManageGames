using ManageGames.Data;
using ManageGames.Models;
using ManageGames.Services.Covers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ManageGames.Services;

/// <summary>What the edit page shows about a game's cover.</summary>
public sealed record CoverInfo(Guid Version, string Source);

/// <summary>A cover's thumbnail; <see cref="Data"/> is empty when the image couldn't be scaled down.</summary>
public sealed record CoverThumbnailData(Guid Version, byte[] Data);

public enum CoverChoiceResult
{
    Saved,
    GameNotFound,
    /// <summary>The image isn't from an active cover source (stale or crafted form).</summary>
    NotAllowed,
    DownloadFailed,
}

/// <summary>
/// The covers of the users' games: stored in the database, found automatically or chosen and uploaded by the user.
/// Like <see cref="GameService"/>, every access is scoped by the owner's id.
/// </summary>
public sealed class CoverService(
    AppDbContext db,
    CoverScraper scraper,
    IOptionsMonitor<CoverOptions> options,
    ILookupNormalizer normalizer,
    ILogger<CoverService> logger)
{
    /// <summary>
    /// The pause between two games in <see cref="ScrapeCoversAsync"/>, to stay well below the sources' rate limits
    /// (IGDB: four requests per second).
    /// </summary>
    public static readonly TimeSpan PauseBetweenGames = TimeSpan.FromMilliseconds(300);

    /// <summary>How many full images <see cref="CreateMissingThumbnailsAsync"/> loads into memory at once.</summary>
    private const int ThumbnailBatchSize = 20;

    public Task<GameCover?> GetCoverAsync(int gameId, Guid userId, CancellationToken cancellationToken = default)
    {
        return db.GameCovers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.GameId == gameId && c.Game!.UserId == userId, cancellationToken);
    }

    /// <summary>The small version for the lists; null without a cover, empty when the image couldn't be scaled down.</summary>
    public Task<CoverThumbnailData?> GetThumbnailAsync(int gameId, Guid userId, CancellationToken cancellationToken = default)
    {
        return db.GameCovers
            .Where(c => c.GameId == gameId && c.Game!.UserId == userId)
            .Select(c => new CoverThumbnailData(c.Version, c.Thumbnail ?? Array.Empty<byte>()))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<CoverInfo?> GetCoverInfoAsync(int gameId, Guid userId, CancellationToken cancellationToken = default)
    {
        return db.GameCovers
            .Where(c => c.GameId == gameId && c.Game!.UserId == userId)
            .Select(c => new CoverInfo(c.Version, c.Source))
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Stores or replaces the cover, with its thumbnail. <paramref name="isAutomatic"/> marks covers the automatic
    /// search picked, which <c>scrape-covers --refresh</c> may replace; an automatic cover never replaces one the
    /// user chose or uploaded, even one stored while the search was running. Returns false when nothing was stored:
    /// the game doesn't exist, belongs to someone else or, for an automatic cover, already has a chosen one.
    /// </summary>
    public async Task<bool> SetCoverAsync(int gameId, Guid userId, CoverImage image, string source, bool isAutomatic, CancellationToken cancellationToken = default)
    {
        var thumbnail = await CoverThumbnail.CreateAsync(image.Data, cancellationToken) ?? [];
        // One statement that inserts or replaces, so two quick clicks on two covers can't collide; the
        // SELECT only yields a row for the owner's own game, and the WHERE of the update keeps chosen covers.
        var rows = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "GameCovers" ("GameId", "Version", "ContentType", "Data", "Thumbnail", "Source", "IsAutomatic", "CreatedAt", "UpdatedAt")
            SELECT "Id", {Guid.NewGuid()}, {image.ContentType}, {image.Data}, {thumbnail}, {source}, {isAutomatic}, now(), now()
            FROM "Games"
            WHERE "Id" = {gameId} AND "UserId" = {userId}
            ON CONFLICT ("GameId") DO UPDATE SET
                "Version" = excluded."Version",
                "ContentType" = excluded."ContentType",
                "Data" = excluded."Data",
                "Thumbnail" = excluded."Thumbnail",
                "Source" = excluded."Source",
                "IsAutomatic" = excluded."IsAutomatic",
                "UpdatedAt" = excluded."UpdatedAt"
            WHERE NOT excluded."IsAutomatic" OR "GameCovers"."IsAutomatic"
            """, cancellationToken);
        return rows > 0;
    }

    /// <summary>
    /// Creates the thumbnails that are still missing, e.g. of covers stored before thumbnails existed. Runs at
    /// startup; logs and returns how many it created.
    /// </summary>
    public async Task<int> CreateMissingThumbnailsAsync(CancellationToken cancellationToken = default)
    {
        var created = 0;
        while (true)
        {
            var batch = await db.GameCovers
                .Where(c => c.Thumbnail == null)
                .OrderBy(c => c.GameId)
                .Select(c => new { c.GameId, c.Version, c.Data })
                .Take(ThumbnailBatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0)
            {
                if (created > 0)
                {
                    logger.ThumbnailsCreated(created);
                }
                return created;
            }

            foreach (var cover in batch)
            {
                var thumbnail = await CoverThumbnail.CreateAsync(cover.Data, cancellationToken) ?? [];
                // Only if the cover wasn't replaced meanwhile (a replaced one has its thumbnail already). An image
                // that can't be scaled down gets an empty one, so it isn't tried again at every start.
                created += await db.GameCovers
                    .Where(c => c.GameId == cover.GameId && c.Version == cover.Version && c.Thumbnail == null)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.Thumbnail, thumbnail), cancellationToken);
            }
        }
    }

    /// <summary>Returns false when the game doesn't exist or belongs to someone else.</summary>
    public async Task<bool> RemoveCoverAsync(int gameId, Guid userId, CancellationToken cancellationToken = default)
    {
        if (!await OwnsGameAsync(gameId, userId, cancellationToken))
        {
            return false;
        }

        await db.GameCovers.Where(c => c.GameId == gameId).ExecuteDeleteAsync(cancellationToken);
        return true;
    }

    /// <summary>Downloads and stores a cover the user picked from the search results.</summary>
    public async Task<CoverChoiceResult> ChooseCoverAsync(int gameId, Guid userId, string? providerName, string? imageUrl, CancellationToken cancellationToken = default)
    {
        var provider = scraper.FindProvider(providerName);
        if (provider == null || !Uri.TryCreate(imageUrl, UriKind.Absolute, out var url) || !provider.IsOwnImage(url))
        {
            return CoverChoiceResult.NotAllowed;
        }
        if (!await OwnsGameAsync(gameId, userId, cancellationToken))
        {
            return CoverChoiceResult.GameNotFound;
        }

        var image = await scraper.DownloadAsync(url, cancellationToken);
        if (image == null)
        {
            return CoverChoiceResult.DownloadFailed;
        }
        return await SetCoverAsync(gameId, userId, image, provider.Name, isAutomatic: false, cancellationToken) ? CoverChoiceResult.Saved : CoverChoiceResult.GameNotFound;
    }

    /// <summary>
    /// The automatic search for a game that has no cover yet, e.g. right after it was added. Returns whether
    /// it found and stored one; it never fails because a source is down or slow.
    /// </summary>
    public async Task<bool> FindMissingCoverAsync(int gameId, Guid userId, CancellationToken cancellationToken = default)
    {
        if (scraper.GetActiveProviders().Count == 0)
        {
            return false;
        }

        var game = await db.Games
            .Where(g => g.Id == gameId && g.UserId == userId && g.Cover == null)
            .Select(g => new { g.Name, ConsoleName = g.Console != null ? g.Console.Name : null })
            .FirstOrDefaultAsync(cancellationToken);
        return game != null && await SearchAndStoreAsync(gameId, userId, game.Name, game.ConsoleName, preferredRegionOnly: false, cancellationToken);
    }

    /// <summary>
    /// For the <c>scrape-covers</c> command: the automatic search for every game without a cover, of one user or
    /// of all. With <paramref name="refresh"/>, also for the covers the automatic search picked earlier, which are
    /// replaced if a source has one of a preferred region (<see cref="CoverOptions.Regions"/>); covers the user
    /// chose or uploaded are never touched. Returns false when no source is configured or the user doesn't exist.
    /// </summary>
    public async Task<bool> ScrapeCoversAsync(string? username, bool refresh, TimeSpan pauseBetweenGames, CancellationToken cancellationToken = default)
    {
        if (scraper.GetActiveProviders().Count == 0)
        {
            logger.NoCoverProviders();
            return false;
        }

        Guid? userId = null;
        if (username != null)
        {
            var normalizedName = normalizer.NormalizeName(username);
            userId = await db.Users.Where(u => u.NormalizedUserName == normalizedName).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(cancellationToken);
            if (userId == null)
            {
                logger.UnknownUser(username);
                return false;
            }
        }

        var games = await db.Games
            .Where(g => (g.Cover == null || (refresh && g.Cover.IsAutomatic)) && (userId == null || g.UserId == userId))
            .OrderBy(g => g.Id)
            .Select(g => new { g.Id, g.UserId, g.Name, ConsoleName = g.Console != null ? g.Console.Name : null, HasCover = g.Cover != null })
            .ToListAsync(cancellationToken);
        var stored = 0;
        foreach (var game in games)
        {
            // An automatic cover is only worth replacing with one of a preferred region.
            if (await SearchAndStoreAsync(game.Id, game.UserId, game.Name, game.ConsoleName, preferredRegionOnly: game.HasCover, cancellationToken))
            {
                stored++;
            }
            await Task.Delay(pauseBetweenGames, cancellationToken);
        }
        logger.CoversScraped(games.Count, stored);
        return true;
    }

    private async Task<bool> SearchAndStoreAsync(int gameId, Guid userId, string title, string? consoleName, bool preferredRegionOnly, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.CurrentValue.AutoSearchTimeout);
        FoundCover? found;
        try
        {
            found = await scraper.FindCoverAsync(title, consoleName, preferredRegionOnly, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.CoverSearchTimedOut(title);
            return false;
        }

        if (found == null)
        {
            logger.NoCoverFound(title);
            return false;
        }
        logger.CoverFound(title, found.Provider, found.MatchedTitle, found.Region ?? "-");
        return await SetCoverAsync(gameId, userId, found.Image, found.Provider, isAutomatic: true, cancellationToken);
    }

    private Task<bool> OwnsGameAsync(int gameId, Guid userId, CancellationToken cancellationToken)
    {
        return db.Games.AnyAsync(g => g.Id == gameId && g.UserId == userId, cancellationToken);
    }
}
