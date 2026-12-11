namespace ManageGames.Services;

/// <summary>
/// Messages for the person who starts the app or runs one of its commands, such as the generated one-time
/// passwords. They go to the console only, never to the log: logs are often collected, forwarded and kept for a
/// long time, but a password must not be.
/// </summary>
public interface IOperatorConsole
{
    void WriteLine(string message);
}

/// <summary>Writes to the standard output.</summary>
public sealed class OperatorConsole : IOperatorConsole
{
    public void WriteLine(string message)
    {
        Console.Out.WriteLine(message);
    }
}
