using XTerminal.Core.Language;

namespace XTerminal.UI.Demo;

/// <summary>A fixed, in-memory Here for the walking skeleton: a small .NET repository at <c>C:\src\app</c>. It never
/// reads the disk, so the strip reads the same on every machine and in the headless tests. The real stat cache,
/// git cache and PATH cache come with the session in M1.</summary>
internal sealed class DemoHere : IPathCache, IGitCache, IProgramCache, IPackageCache, IBlockCache
{
    /// <summary>Here.</summary>
    public const string Folder = @"C:\src\app";

    /// <summary>The home folder.</summary>
    public const string Home = @"C:\Users\demo";

    private static readonly char[] Separators = ['\\', '/'];

    private static readonly string[] Entries =
    [
        @"src\", @"src\App\", @"src\App\App.csproj", @"src\App\Program.cs", @"tests\", @"docs\",
        "app.slnx", "README.md", ".gitignore",
    ];

    private static readonly string[] ProjectExtensions = [".csproj", ".fsproj", ".vbproj", ".sln", ".slnx"];

    private readonly HashSet<string> _folders = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _files = new(StringComparer.OrdinalIgnoreCase);

    public DemoHere()
    {
        AddFolder(Folder);
        AddFolder(Home);
        foreach (string entry in Entries)
        {
            string full = Resolve(entry);
            if (entry.EndsWith('\\'))
            {
                AddFolder(full);
            }
            else
            {
                _files.Add(full);
                AddFolder(Parent(full)!);
            }
        }
    }

    /// <summary>The snapshot the language reads.</summary>
    public HereSnapshot Snapshot => new(Folder, Home, this, this, this, this, this);

    public bool InRepository => true;

    public BlockInfo? Last => null;

    public PathKind Probe(string path)
    {
        string full = Resolve(path);
        return _folders.Contains(full) ? PathKind.Folder : _files.Contains(full) ? PathKind.File : PathKind.None;
    }

    public bool HoldsProject(string folder)
    {
        string full = Resolve(folder);
        return _files.Any(file => string.Equals(Parent(file), full, StringComparison.OrdinalIgnoreCase)
            && ProjectExtensions.Any(extension => file.EndsWith(extension, StringComparison.OrdinalIgnoreCase)));
    }

    public IReadOnlyList<string> ListFolders(string folder)
    {
        string full = Resolve(folder);
        return [.. _folders
            .Where(f => string.Equals(Parent(f), full, StringComparison.OrdinalIgnoreCase))
            .Select(f => f[(f.LastIndexOf('\\') + 1)..])
            .Order(StringComparer.OrdinalIgnoreCase)];
    }

    public Existence BranchExists(string name) =>
        name is "main" or "feature" ? Existence.Yes : Existence.No;

    public Existence IsOnPath(string program)
    {
        string name = Path.GetFileNameWithoutExtension(program);
        return name.Equals("git", StringComparison.OrdinalIgnoreCase) || name.Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? Existence.Yes
            : Existence.No;
    }

    public Existence IsReferenced(string packageId) => Existence.No;

    public BlockInfo? Find(int id) => null;

    /// <summary>Resolves a path against Here with Windows rules, lexically, so it behaves the same on every OS.</summary>
    private static string Resolve(string path)
    {
        bool absolute = path.StartsWith(@"\\", StringComparison.Ordinal)
            || (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && Separators.Contains(path[2]));
        string full = absolute ? path : Folder + @"\" + path;
        var parts = new List<string>();
        foreach (string part in full.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == "..")
            {
                if (parts.Count > 1)
                {
                    parts.RemoveAt(parts.Count - 1);
                }
            }
            else if (part != ".")
            {
                parts.Add(part);
            }
        }

        return string.Join('\\', parts);
    }

    private static string? Parent(string normalized)
    {
        int last = normalized.LastIndexOf('\\');
        return last < 0 ? null : normalized[..last];
    }

    private void AddFolder(string folder)
    {
        for (string? current = folder; current is not null && _folders.Add(current); current = Parent(current))
        {
        }
    }
}
