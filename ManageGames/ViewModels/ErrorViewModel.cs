namespace ManageGames.ViewModels;

/// <summary>The error page shown after an unhandled exception.</summary>
public sealed class ErrorViewModel
{
    /// <summary>The id of the failed request, to find it in the logs.</summary>
    public required string RequestId { get; init; }
}
