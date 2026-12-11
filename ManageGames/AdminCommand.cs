namespace ManageGames;

public enum AdminCommandKind
{
    /// <summary><c>reset-password &lt;username&gt;</c>: gives the account a one-time password and prints it.</summary>
    ResetPassword,

    /// <summary><c>scrape-covers [--refresh] [username]</c>: searches covers for the games that have none.</summary>
    ScrapeCovers,
}

/// <summary>A maintenance command from the command line (see the README), run instead of the web server.</summary>
/// <param name="Kind">The command.</param>
/// <param name="Username">The account to work on; for scrape-covers, null stands for everybody's games.</param>
/// <param name="Refresh">scrape-covers --refresh: also swap automatically found covers for ones of a preferred region.</param>
public sealed record AdminCommand(AdminCommandKind Kind, string? Username, bool Refresh)
{
    /// <summary>Printed when the arguments name no known command or don't fit it.</summary>
    public const string Usage = """
        Usage:
          ManageGames [--Setting=value ...]
              Starts the web app.
          ManageGames reset-password <username> [--Setting=value ...]
              Gives the account a one-time password and prints it.
          ManageGames scrape-covers [--refresh] [<username>] [--Setting=value ...]
              Searches covers for the games without one, of one user or of everybody.
        """;

    private const string RefreshOption = "--refresh";

    /// <summary>
    /// Reads the command line: true with a null command for the web server, whose arguments are all settings;
    /// false when the arguments name no known command or don't fit it, e.g. a misspelled command, which must not
    /// start the web server instead. Settings may follow a command, as long as they carry their value
    /// (<c>--Key=value</c>).
    /// </summary>
    public static bool TryParse(IReadOnlyList<string> args, out AdminCommand? command)
    {
        command = null;
        if (args.Count == 0 || IsSetting(args[0]))
        {
            return true;
        }

        var parameters = args.Skip(1).Where(arg => !(IsSwitch(arg) && arg.Contains('=', StringComparison.Ordinal))).ToList();
        switch (args[0])
        {
            case "reset-password" when parameters is [var username] && !IsSwitch(username):
                command = new AdminCommand(AdminCommandKind.ResetPassword, username, Refresh: false);
                return true;
            case "scrape-covers":
                var usernames = parameters.Where(p => !string.Equals(p, RefreshOption, StringComparison.Ordinal)).ToList();
                if (usernames.Count > 1 || usernames.Any(IsSwitch))
                {
                    return false;
                }
                command = new AdminCommand(AdminCommandKind.ScrapeCovers, usernames.SingleOrDefault(), parameters.Count > usernames.Count);
                return true;
            default:
                return false;
        }
    }

    // What the configuration reads as a setting: --Key=value, --Key value, /Key=value or Key=value.
    private static bool IsSetting(string arg)
    {
        return IsSwitch(arg) || arg.Contains('=', StringComparison.Ordinal);
    }

    private static bool IsSwitch(string arg)
    {
        return arg.StartsWith('-') || arg.StartsWith('/');
    }
}
