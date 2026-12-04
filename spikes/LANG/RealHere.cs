using XTerminal.Core.Language;

namespace XTerminal.Spikes.Lang;

// Caches over the real machine, for --here: so the owner's history lines see real folders and real programs. Branches
// and packages aren't read: they answer Unknown, which only matters for collisions and the Run tie (§4.2). Spike
// code only; Core itself never touches the OS (AGENTS.md rule 3).

/// <summary>The stat cache over the real file system.</summary>
internal sealed class RealPaths(string here) : IPathCache
{
    private static readonly string[] ProjectPatterns = ["*.csproj", "*.fsproj", "*.vbproj", "*.proj", "*.sln", "*.slnx"];

    public PathKind Probe(string path)
    {
        string? full = Full(path);
        return full is null ? PathKind.None : Directory.Exists(full) ? PathKind.Folder : File.Exists(full) ? PathKind.File : PathKind.None;
    }

    public bool HoldsProject(string folder) =>
        Full(folder) is { } full && Directory.Exists(full) && ProjectPatterns.Any(p => Directory.EnumerateFiles(full, p).Any());

    public IReadOnlyList<string> ListFolders(string folder) =>
        Full(folder) is { } full && Directory.Exists(full) ? [.. Directory.GetDirectories(full).Select(Path.GetFileName).OfType<string>()] : [];

    private string? Full(string path)
    {
        try
        {
            return Path.GetFullPath(path, here);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}

/// <summary>Programs on PATH, read once: every file whose extension is in PATHEXT (or any file, off Windows).</summary>
internal sealed class RealPrograms : IProgramCache
{
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly string[] _extensions;

    public RealPrograms()
    {
        _extensions = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD")
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Append(".ps1")
            .ToArray();
        foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            foreach (string file in Directory.EnumerateFiles(folder))
            {
                string name = Path.GetFileName(file);
                _names.Add(name);
                if (_extensions.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
                {
                    _names.Add(Path.GetFileNameWithoutExtension(name));
                }
            }
        }
    }

    public Existence IsOnPath(string program) => _names.Contains(program) ? Existence.Yes : Existence.No;
}

/// <summary>Here's repository, if any. Branch existence isn't read.</summary>
internal sealed class RealGit(string here) : IGitCache
{
    public bool InRepository { get; } = Up(here).Any(folder => Directory.Exists(Path.Combine(folder, ".git")) || File.Exists(Path.Combine(folder, ".git")));

    public Existence BranchExists(string name) => InRepository ? Existence.Unknown : Existence.No;

    private static IEnumerable<string> Up(string folder)
    {
        for (DirectoryInfo? current = new(folder); current is not null; current = current.Parent)
        {
            yield return current.FullName;
        }
    }
}

/// <summary>No package references are read.</summary>
internal sealed class UnknownPackages : IPackageCache
{
    public Existence IsReferenced(string packageId) => Existence.Unknown;
}

/// <summary>An empty Console: no blocks, so <c>Last</c> names nothing.</summary>
internal sealed class NoBlocks : IBlockCache
{
    public BlockInfo? Last => null;

    public BlockInfo? Find(int id) => null;
}
