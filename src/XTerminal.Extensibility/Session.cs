namespace XTerminal.Extensibility;

/// <summary>The session as a command sees it, frozen when the line was bound (architecture §3.2, §5.3): a
/// <c>Navigate</c> that runs meanwhile doesn't change it. Preview API (D-032, AQ-34).</summary>
public interface ISessionSnapshot
{
    /// <summary>The Console's name.</summary>
    string ConsoleName { get; }

    /// <summary>Here, an absolute Windows path.</summary>
    string Here { get; }

    /// <summary>The user's home folder, an absolute Windows path.</summary>
    string Home { get; }

    /// <summary>The session's environment variables. Names compare case-insensitively, as on Windows.</summary>
    IReadOnlyDictionary<string, string> Environment { get; }
}

/// <summary>Changes the session's state (architecture §3.2, §5.3). Only commands with
/// <see cref="Traits.SessionState"/> receive it; they run on the session's serial queue, so changes apply in the
/// order the lines were entered. Preview API (D-032, AQ-34).</summary>
public interface ISessionMutator
{
    /// <summary>Makes a folder Here and pushes the old Here on the back stack. The command checks that the folder
    /// exists first.</summary>
    /// <param name="folder">The folder, an absolute Windows path.</param>
    /// <param name="cancellationToken">Cancels the change.</param>
    ValueTask NavigateAsync(string folder, CancellationToken cancellationToken);

    /// <summary>Pops the back stack and makes that folder Here.</summary>
    /// <param name="cancellationToken">Cancels the change.</param>
    /// <returns>The new Here, or null when the back stack is empty.</returns>
    ValueTask<string?> BackAsync(CancellationToken cancellationToken);
}
