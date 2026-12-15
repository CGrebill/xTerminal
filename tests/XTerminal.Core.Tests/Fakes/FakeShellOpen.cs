using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Fakes;

// Shared by source link with XTerminal.Modules.Tests, XTerminal.UI.Tests and the latency bench (D-089 item 5), so it
// uses only the public API and nothing from xUnit.

/// <summary>A shell that records what it was asked to open and opens nothing; it can be scripted to fail.</summary>
internal sealed class FakeShellOpen : IShellOpen
{
    private readonly List<string> _opened = [];

    /// <summary>When set, every call throws it.</summary>
    public CommandException? Failure { get; set; }

    /// <summary>The paths opened, in order.</summary>
    public IReadOnlyList<string> Opened
    {
        get
        {
            lock (_opened)
            {
                return [.. _opened];
            }
        }
    }

    public ValueTask OpenAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Failure is { } failure)
        {
            throw failure;
        }

        lock (_opened)
        {
            _opened.Add(path);
        }

        return ValueTask.CompletedTask;
    }
}
