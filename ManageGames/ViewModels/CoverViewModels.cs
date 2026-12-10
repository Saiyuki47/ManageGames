using ManageGames.Services.Covers;

namespace ManageGames.ViewModels;

/// <summary>The page to pick a game's cover from the search results.</summary>
public sealed class CoverPickerViewModel
{
    public int GameId { get; set; }
    public string GameName { get; set; } = string.Empty;
    public string? ConsoleName { get; set; }

    /// <summary>What was searched for: the game's title, unless the user typed something else.</summary>
    public string Query { get; set; } = string.Empty;

    /// <summary>False while no cover source has credentials; only uploading works then.</summary>
    public bool HasProviders { get; set; }

    public IReadOnlyList<RankedCover> Results { get; set; } = [];
    public IReadOnlyList<string> FailedProviders { get; set; } = [];
}
