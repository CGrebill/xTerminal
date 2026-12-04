namespace XTerminal.Core.Language;

/// <summary>The command language (architecture §4.3). Synchronous and side-effect free: it never runs anything.
/// <c>Parse</c>, <c>Bind</c> and <c>CompleteAsync</c> of §4.3 arrive with the input editor (M1); today the whole
/// of §4.3 is one call, <see cref="Interpret"/>.</summary>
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
    IProgramCache Programs, IPackageCache Packages, IBlockCache Blocks);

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

/// <summary>A block's state, as far as the language cares (architecture §5.2).</summary>
public enum BlockState
{
    /// <summary>Still running.</summary>
    Running,

    /// <summary>Completed.</summary>
    Completed,

    /// <summary>Failed.</summary>
    Failed,

    /// <summary>Canceled.</summary>
    Canceled,
}

/// <summary>A block in the Console.</summary>
/// <param name="Id">The block number.</param>
/// <param name="State">Its state.</param>
/// <param name="ItemCount">How many items it produced.</param>
/// <param name="ItemType">The item type's name, e.g. <c>FileEntry</c>, or null.</param>
public sealed record BlockInfo(int Id, BlockState State, int ItemCount, string? ItemType);
