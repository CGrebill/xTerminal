namespace XTerminal.Extensibility;

/// <summary>The only door from a command to xTerminal's services (architecture §3.2). Every member is an interface,
/// so hosts and tests can build one. Members are added as the milestones that need them are built. Preview API
/// (D-032, AQ-34).</summary>
public sealed class CommandContext
{
    /// <summary>The session as it was when the line was bound: Here, Home and the environment (§5.3).</summary>
    public required ISessionSnapshot Session { get; init; }

    /// <summary>Who started the run, the command's provenance, its block and its mode.</summary>
    public required InvocationInfo Invocation { get; init; }

    /// <summary>Where results go.</summary>
    public required IResultWriter Out { get; init; }

    /// <summary>Read-only file system queries.</summary>
    public required IFileQueries Files { get; init; }

    /// <summary>Where every side effect goes.</summary>
    public required IEffects Effects { get; init; }

    /// <summary>Changes the session's state. Set only for commands with <see cref="Traits.SessionState"/>.</summary>
    public ISessionMutator? SessionState { get; init; }

    /// <summary>Reports progress (§3.9).</summary>
    public required IProgressReporter Progress { get; init; }

    /// <summary>Asks the user while the command runs (§3.9).</summary>
    public required IUserInteraction User { get; init; }

    /// <summary>The shared text codec (§7.7): detects a file's encoding, line ends and kind, and decodes it.</summary>
    public required ITextFileCodec Text { get; init; }

    /// <summary>Opens files and folders in their default apps (§2.5).</summary>
    public required IShellOpen Shell { get; init; }

    /// <summary>Starts programs (§7.2). Changing runs go through <see cref="IEffects.RunChangingAsync"/>.</summary>
    public required IProcessRunner Processes { get; init; }

    /// <summary>The Console's blocks, for <c>Stop</c>. Set only for commands of <see cref="Provenance.Core"/> (§2.3 rule
    /// 1); null otherwise.</summary>
    public IBlockControl? Blocks { get; init; }

    /// <summary>The undo journal. Set only for commands of <see cref="Provenance.Core"/> (§2.3 rule 1); null otherwise.</summary>
    public IUndoService? Undo { get; init; }
}
