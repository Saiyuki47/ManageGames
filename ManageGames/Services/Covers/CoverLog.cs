using ManageGames.Helpers;

namespace ManageGames.Services.Covers;

/// <summary>
/// Log messages of the cover search, as source-generated log messages. Their texts are <see cref="LogText"/>s:
/// titles, regions and addresses come from the sources and may contain control characters.
/// </summary>
public static partial class CoverLog
{
    [LoggerMessage(EventId = 2000, Level = LogLevel.Warning, Message = "The cover search at {Provider} failed.")]
    public static partial void CoverSearchFailed(this ILogger logger, LogText provider, Exception exception);

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning, Message = "Could not download the cover {Url}: {Reason}.")]
    public static partial void CoverDownloadFailed(this ILogger logger, LogText url, LogText reason);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Information, Message = "Found a cover for '{Title}' at {Provider} (as '{MatchedTitle}', region {Region}).")]
    public static partial void CoverFound(this ILogger logger, LogText title, LogText provider, LogText matchedTitle, LogText region);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Information, Message = "Found no fitting cover for '{Title}'.")]
    public static partial void NoCoverFound(this ILogger logger, LogText title);

    [LoggerMessage(EventId = 2004, Level = LogLevel.Warning, Message = "The cover search for '{Title}' took too long and was stopped.")]
    public static partial void CoverSearchTimedOut(this ILogger logger, LogText title);

    [LoggerMessage(EventId = 2005, Level = LogLevel.Error, Message = "No cover source is configured. Add the credentials of ScreenScraper, IGDB or SteamGridDB (see the README).")]
    public static partial void NoCoverProviders(this ILogger logger);

    [LoggerMessage(EventId = 2006, Level = LogLevel.Error, Message = "There is no user '{Username}'.")]
    public static partial void UnknownUser(this ILogger logger, LogText username);

    [LoggerMessage(EventId = 2007, Level = LogLevel.Information, Message = "Searched covers for {Searched} games and stored {Stored}.")]
    public static partial void CoversScraped(this ILogger logger, int searched, int stored);

    [LoggerMessage(EventId = 2008, Level = LogLevel.Information, Message = "Created {Count} missing cover thumbnails.")]
    public static partial void ThumbnailsCreated(this ILogger logger, int count);
}
