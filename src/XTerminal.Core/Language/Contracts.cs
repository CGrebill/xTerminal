namespace XTerminal.Core.Language;

/// <summary>The command language (architecture §4.3). Synchronous and side-effect free: it never runs anything.
/// <see cref="Interpret"/> is §4.3's parse, bind to candidates, rank and Enter rule in one call; <see cref="Bind"/>
/// turns a candidate into a typed <see cref="Engine.BoundCommand"/>. <c>CompleteAsync</c> arrives with completion.</summary>
public interface ICommandLanguage
{
    /// <summary>Resolves one line as §4.3 describes: tokenize, collect and bind candidates from every source,
    /// rank them, apply the Enter rule and render the interpretation strip. Under 2 ms (Spike LANG go bar).</summary>
    /// <param name="text">The line as typed.</param>
    /// <param name="context">The registry, Vocabulary and Here snapshots.</param>
    Interpretation Interpret(string text, ParseContext context);

    /// <summary>Renders an id form as text in the user's words. The text parses back to the same form (§4.10):
    /// when the plain rendering doesn't, the kind word is added, values are quoted or <c>.\</c> is used. When no text
    /// parses back, the result fails, and the caller reports it (D-078).</summary>
    /// <param name="form">The unbound id form.</param>
    /// <param name="context">The registry, Vocabulary and Here snapshots.</param>
    RenderResult ToCanonicalText(CommandForm form, ParseContext context);

    /// <summary>Binds a candidate of <see cref="Interpret"/> to a typed, runnable command (§4.3, §4.10): path values
    /// are resolved against the Here of <paramref name="context"/>, which the command keeps (§5.3, D-089 item 2).
    /// The values are the ones the candidate's line was parsed to, quoting included.</summary>
    /// <param name="candidate">A runnable candidate from <see cref="Interpret"/>.</param>
    /// <param name="context">The snapshots to bind against: Here, Home and the environment.</param>
    BindResult Bind(Candidate candidate, ParseContext context);
}

/// <summary>The result of <see cref="ICommandLanguage.Bind"/>: the bound command, or why there is none.</summary>
/// <param name="Command">The bound command, or null when binding failed.</param>
/// <param name="Diagnostics">Why binding failed, or notes.</param>
public sealed record BindResult(Engine.BoundCommand? Command, IReadOnlyList<LanguageDiagnostic> Diagnostics)
{
    /// <summary>True when <see cref="Command"/> is set.</summary>
    [System.Diagnostics.CodeAnalysis.MemberNotNullWhen(true, nameof(Command))]
    public bool Succeeded => Command is not null;
}

/// <summary>An id form rendered as text (§4.10, D-078): the text that parses back to the form, or why there is none.</summary>
/// <param name="Text">The text, or null when no text parses back to the form.</param>
/// <param name="Problem">Why rendering failed, or null.</param>
public sealed record RenderResult(string? Text, string? Problem)
{
    /// <summary>True when <see cref="Text"/> parses back to the form.</summary>
    [System.Diagnostics.CodeAnalysis.MemberNotNullWhen(true, nameof(Text))]
    public bool Succeeded => Text is not null;
}

/// <summary>What a line is interpreted against (architecture §4.3): frozen snapshots, so a line always reads
/// the same state.</summary>
/// <param name="Registry">The commands.</param>
/// <param name="Vocabulary">The Vocabulary snapshot (§4.5).</param>
/// <param name="Here">The session's Here and its existence caches.</param>
public sealed record ParseContext(CommandRegistry Registry, IVocabulary Vocabulary, HereSnapshot Here)
{
    /// <summary>The session's environment variables, read to expand <c>%NAME%</c> in path values (§3.3, AQ-61, D-078).
    /// Names compare case-insensitively, as on Windows. Empty unless given.</summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = System.Collections.ObjectModel.ReadOnlyDictionary<string, string>.Empty;
}

/// <summary>Here and the caches the language reads (architecture §4.2 Existence). All reads are synchronous
/// cache lookups, so interpreting a line never waits.</summary>
/// <param name="Folder">Here, as an absolute Windows path.</param>
/// <param name="Home">The user's home folder.</param>
/// <param name="Paths">The stat cache.</param>
/// <param name="Git">The git module's cached refs.</param>
/// <param name="Programs">Programs on PATH.</param>
/// <param name="Packages">The package references of Here's project.</param>
/// <param name="Blocks">The Console's blocks.</param>
public sealed record HereSnapshot(string Folder, string Home, IPathCache Paths, IGitCache Git,
    IProgramCache Programs, IPackageCache Packages, IBlockCache Blocks)
{
    /// <summary>The undo journal as this Console sees it, for the strip of an <c>Undo</c> line (AQ-83). Empty unless given.</summary>
    public IUndoCache Undo { get; init; } = EmptyUndoCache.Instance;

    /// <summary>The known folders by special word (<c>Desktop</c>, <c>Downloads</c>), read once when the host was built
    /// (§4.2). A word that isn't here doesn't bind. Empty unless given.</summary>
    public IReadOnlyDictionary<string, string> KnownFolders { get; init; } =
        System.Collections.ObjectModel.ReadOnlyDictionary<string, string>.Empty;
}

/// <summary>A synchronous view of the undo journal for one Console (AQ-83): what <c>Undo</c> and <c>Undo #n</c> would
/// reverse. Reads never wait.</summary>
public interface IUndoCache
{
    /// <summary>What a bare <c>Undo</c> reverses: the Console's newest Open entry, from this run or an earlier one.</summary>
    UndoTargetInfo? Latest { get; }

    /// <summary>What <c>Undo #n</c> reverses: block n of this run, or null when it recorded nothing.</summary>
    /// <param name="blockNumber">The block number.</param>
    UndoTargetInfo? ForBlock(int blockNumber);
}

/// <summary>What an <c>Undo</c> line would reverse (AQ-83).</summary>
/// <param name="BlockNumber">The block's number.</param>
/// <param name="ThisRun">True when the block ran since xTerminal last started.</param>
/// <param name="Text">The block's command in the user's words.</param>
/// <param name="Steps">How many steps it would reverse.</param>
/// <param name="IsNewestBlock">True when it is the Console's newest block, so Enter doesn't ask first.</param>
public sealed record UndoTargetInfo(int BlockNumber, bool ThisRun, string Text, int Steps, bool IsNewestBlock)
{
    /// <summary>The Console's blocks after it, which stay as they are; empty for a block of an earlier run.</summary>
    public IReadOnlyList<int> NewerBlocks { get; init; } = [];

    /// <summary>True when the entry was already undone.</summary>
    public bool Undone { get; init; }
}

/// <summary>An undo view with nothing in it.</summary>
public sealed class EmptyUndoCache : IUndoCache
{
    /// <summary>The one instance.</summary>
    public static EmptyUndoCache Instance { get; } = new();

    /// <inheritdoc/>
    public UndoTargetInfo? Latest => null;

    /// <inheritdoc/>
    public UndoTargetInfo? ForBlock(int blockNumber) => null;
}

/// <summary>Whether something exists, as far as a cache knows. Unknown counts as a possible collision (§4.2).</summary>
public enum Existence
{
    /// <summary>It doesn't exist.</summary>
    No,

    /// <summary>It exists.</summary>
    Yes,

    /// <summary>The cache doesn't know yet (cold cache, slow or network drive).</summary>
    Unknown,
}

/// <summary>What a path names, as far as the stat cache knows.</summary>
public enum PathKind
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>A file.</summary>
    File,

    /// <summary>A folder.</summary>
    Folder,

    /// <summary>The cache doesn't know yet.</summary>
    Unknown,
}

/// <summary>The stat cache. Paths are relative to Here or absolute, with Windows rules on every OS.</summary>
public interface IPathCache
{
    /// <summary>What the path names.</summary>
    /// <param name="path">The path as written.</param>
    PathKind Probe(string path);

    /// <summary>True when the folder holds a project or solution (provider dispatch and the <c>Run</c> tie).</summary>
    /// <param name="folder">The folder as written.</param>
    bool HoldsProject(string folder);

    /// <summary>The names of the folder's subfolders, for "did you mean" suggestions.</summary>
    /// <param name="folder">The folder as written.</param>
    IReadOnlyList<string> ListFolders(string folder);
}

/// <summary>The git module's cached refs.</summary>
public interface IGitCache
{
    /// <summary>True when Here is inside a repository.</summary>
    bool InRepository { get; }

    /// <summary>Whether a local branch exists.</summary>
    /// <param name="name">The branch name.</param>
    Existence BranchExists(string name);
}

/// <summary>Programs on PATH.</summary>
public interface IProgramCache
{
    /// <summary>Whether a program word or executable name is on PATH.</summary>
    /// <param name="program">The program as written.</param>
    Existence IsOnPath(string program);
}

/// <summary>The package references of Here's project.</summary>
public interface IPackageCache
{
    /// <summary>Whether the project references the package.</summary>
    /// <param name="packageId">The package id.</param>
    Existence IsReferenced(string packageId);
}

/// <summary>The Console's blocks.</summary>
public interface IBlockCache
{
    /// <summary>The block with this number, or null.</summary>
    /// <param name="id">The block number.</param>
    BlockInfo? Find(int id);

    /// <summary>What <c>Last</c> names: the newest completed block that produced items (§4.1), or null.</summary>
    BlockInfo? Last { get; }
}

/// <summary>A block's state (architecture §5.2): one state machine for the Console, Activity, the pulse, <c>Last</c>,
/// history and RPC.</summary>
public enum BlockState
{
    /// <summary>Created; the policy hasn't decided yet.</summary>
    Pending,

    /// <summary>Waiting for the user's approval or confirmation.</summary>
    AwaitingApproval,

    /// <summary>Waiting for a busy concurrency key.</summary>
    Queued,

    /// <summary>Running.</summary>
    Running,

    /// <summary>Waiting for input: a prompt, stdin, a sign-in or the Editor.</summary>
    NeedsInput,

    /// <summary>Stop was asked for; still winding down.</summary>
    Stopping,

    /// <summary>Finished without errors.</summary>
    Succeeded,

    /// <summary>Finished, with per-item errors (CompletedWithWarnings).</summary>
    Warnings,

    /// <summary>Failed.</summary>
    Failed,

    /// <summary>Stopped; partial items are kept.</summary>
    Cancelled,

    /// <summary>Stopped by detaching an in-process command that didn't stop in time; partial items are kept.</summary>
    Abandoned,

    /// <summary>Not run: the policy or the user said no.</summary>
    Denied,

    /// <summary>Only previewed (the <c>Preview</c> option).</summary>
    Previewed,

    /// <summary>The app stopped while it ran (found at the next start, §10.9).</summary>
    Interrupted,
}

/// <summary>Questions about a <see cref="BlockState"/> (architecture §5.2 table).</summary>
public static class BlockStates
{
    /// <summary>True for the states that count as completed for <c>Last</c> and <c>Run #n</c>: Succeeded, Warnings,
    /// Failed, Cancelled and Abandoned (§5.2).</summary>
    /// <param name="state">The state.</param>
    public static bool IsCompleted(this BlockState state) =>
        state is BlockState.Succeeded or BlockState.Warnings or BlockState.Failed or BlockState.Cancelled or BlockState.Abandoned;

    /// <summary>True for every final state: the completed ones, Denied, Previewed and Interrupted.</summary>
    /// <param name="state">The state.</param>
    public static bool IsFinal(this BlockState state) =>
        state.IsCompleted() || state is BlockState.Denied or BlockState.Previewed or BlockState.Interrupted;
}

/// <summary>A block in the Console.</summary>
/// <param name="Id">The block number.</param>
/// <param name="State">Its state.</param>
/// <param name="ItemCount">How many items it produced.</param>
/// <param name="ItemType">The item type's name, e.g. <c>FileEntry</c>, or null.</param>
public sealed record BlockInfo(int Id, BlockState State, int ItemCount, string? ItemType);
