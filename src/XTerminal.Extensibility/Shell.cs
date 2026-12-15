namespace XTerminal.Extensibility;

/// <summary>Opens files and folders in their default apps (architecture §2.5). Commands reach it as
/// <see cref="CommandContext.Shell"/>. A Preview pass gets a shell that opens nothing, since a preview changes nothing
/// (§3.5). Preview API (D-032, AQ-34).</summary>
public interface IShellOpen
{
    /// <summary>Opens a file or folder in its default app and returns once Windows has started it; it never waits for
    /// the app.</summary>
    /// <param name="path">An absolute path to a file or folder.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="CommandException">With the code <c>files.no-app</c>, <c>files.open-cancelled</c>,
    /// <c>files.open-unavailable</c>, <c>files.not-found</c> or <c>files.access-denied</c>.</exception>
    ValueTask OpenAsync(string path, CancellationToken cancellationToken);
}
