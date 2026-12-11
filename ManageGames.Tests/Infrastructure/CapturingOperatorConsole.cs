using System.Collections.Concurrent;
using ManageGames.Services;

namespace ManageGames.Tests.Infrastructure;

/// <summary>Collects what the app prints for the operator, such as one-time passwords.</summary>
public sealed class CapturingOperatorConsole : IOperatorConsole
{
    private readonly ConcurrentQueue<string> _lines = new();

    public IEnumerable<string> Lines => _lines;

    public void WriteLine(string message)
    {
        _lines.Enqueue(message);
    }
}
