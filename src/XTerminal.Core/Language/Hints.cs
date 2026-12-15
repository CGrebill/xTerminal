using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>Cross-word hints (architecture §4.1), fired from a token's shape before any network lookup. They
/// suggest a line in default words and never run it. Provisional (M0): the table names built-in default words,
/// and a hint is offered only when its suggested word is registered.</summary>
internal static class Hints
{
    private static readonly string[] ProjectExtensions = [".csproj", ".fsproj", ".vbproj", ".proj", ".sln", ".slnx"];

    public static IEnumerable<LanguageDiagnostic> CrossWord(string word, IReadOnlyList<Token> rest, HereSnapshot here, CommandRegistry registry)
    {
        bool Registered(string w) => registry.Commands.Any(c => string.Equals(c.Word, w, StringComparison.Ordinal));
        string? value = rest.Count == 1 ? rest[0].Text : null;
        string Line(string w) => value!.Any(char.IsWhiteSpace) ? $"{w} \"{value}\"" : $"{w} {value}";
        PathKind kind = value is null ? PathKind.None : here.Paths.Probe(value);
        bool exists = kind is PathKind.File or PathKind.Folder;

        (string Message, string[] Suggestions)? hint = word switch
        {
            "View" when kind == PathKind.Folder && Registered("List") => ($"{value} is a folder: `{Line("List")}`", [Line("List")]),
            "Remove" when value is not null && (IsPathLike(value) || exists) && Registered("Delete") =>
                ($"To delete a file: `{Line("Delete")}`", [Line("Delete")]),
            "Add" when value is not null && (IsPathLike(value) || exists) && Registered("Stage") =>
                ($"To stage a change: `{Line("Stage")}`", [Line("Stage")]),
            "Restore" when value is not null && (kind == PathKind.File || HasFileExtension(value)) && Registered("Discard") =>
                ($"To throw away changes: `{Line("Discard")}`", [Line("Discard")]),
            "Update" when rest.Count == 0 && Registered("Show") =>
                ("`Update All` for packages; `Show updates` for xTerminal.", ["Update All", "Show updates"]),
            _ => null,
        };
        if (hint is { } found)
        {
            yield return new LanguageDiagnostic("CrossWordHint", Severity.Info, found.Message, found.Suggestions,
                rest.Count > 0 ? rest[0].Start : 0, rest.Count > 0 ? rest[0].End - rest[0].Start : 0);
        }
    }

    /// <summary>Subfolders whose names are close to a missing folder's, for "did you mean" (§4.4 <c>Navigate src</c>).</summary>
    public static IEnumerable<string> SimilarFolders(string value, HereSnapshot here)
    {
        int separator = value.LastIndexOfAny(['\\', '/']);
        string parent = separator < 0 ? "." : value[..(separator + 1)];
        string name = value[(separator + 1)..];
        return here.Paths.ListFolders(parent)
            .Where(folder => Distance(name, folder) is int d && d <= 2 && d < name.Length)
            .Select(folder => separator < 0 ? folder : parent + folder);
    }

    /// <summary>Optimal string alignment distance, case-insensitive: edits, with a swap of neighbours as one edit.</summary>
    public static int Distance(string a, string b)
    {
        a = a.ToUpperInvariant();
        b = b.ToUpperInvariant();
        int[,] d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++)
        {
            d[i, 0] = i;
        }

        for (int j = 0; j <= b.Length; j++)
        {
            d[0, j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                }
            }
        }

        return d[a.Length, b.Length];
    }

    private static bool IsPathLike(string text) =>
        text.AsSpan().IndexOfAny('\\', '/', ':') >= 0 || text.StartsWith('.') || text.StartsWith('~');

    /// <summary>A short extension that isn't a project's (<c>a.cs</c>, <c>notes.txt</c>).</summary>
    private static bool HasFileExtension(string text)
    {
        int dot = text.LastIndexOf('.');
        return dot > 0 && text.Length - dot - 1 is >= 1 and <= 4 && text[(dot + 1)..].All(char.IsAsciiLetterOrDigit)
            && !ProjectExtensions.Any(e => text.EndsWith(e, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>Windows path rules applied lexically, so the core behaves the same on every OS (D-068).</summary>
internal static class WindowsPath
{
    public static bool IsAbsolute(string path) =>
        IsUnc(path)
        || (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/');

    /// <summary>A share path: two separators in any mix (<c>\\server</c>, <c>//server</c>).</summary>
    private static bool IsUnc(string path) => path.Length >= 2 && path[0] is '\\' or '/' && path[1] is '\\' or '/';

    /// <summary>Resolves a path against a folder: <c>\</c> separators, no <c>.</c> or <c>..</c>, no trailing separator.</summary>
    public static string Resolve(string folder, string path)
    {
        string full = IsAbsolute(path) ? path : folder.TrimEnd('\\', '/') + @"\" + path;
        bool unc = IsUnc(full);
        var parts = new List<string>();
        foreach (string part in full.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".")
            {
                continue;
            }

            if (part == "..")
            {
                if (parts.Count > (unc ? 2 : 1))
                {
                    parts.RemoveAt(parts.Count - 1);
                }

                continue;
            }

            parts.Add(part);
        }

        return (unc ? @"\\" : string.Empty) + string.Join('\\', parts);
    }

    /// <summary>Like <see cref="Resolve"/>, but a drive root keeps its separator (<c>C:\</c>, never the drive-relative
    /// <c>C:</c>), so the result can be handed to the file system.</summary>
    public static string Full(string folder, string path)
    {
        // A bare drive (D:) is its root: xTerminal keeps no current folder per drive.
        if (path.Length == 2 && char.IsAsciiLetter(path[0]) && path[1] == ':')
        {
            path += @"\";
        }

        // A root-relative path (\Windows) is under Here's drive, as on Windows.
        if (path.Length > 0 && path[0] is '\\' or '/' && !IsAbsolute(path) && folder.Length >= 2 && char.IsAsciiLetter(folder[0]) && folder[1] == ':')
        {
            path = folder[..2] + @"\" + path.TrimStart('\\', '/');
        }

        string full = Resolve(folder, path);
        return full.Length == 2 && char.IsAsciiLetter(full[0]) && full[1] == ':' ? full + @"\" : full;
    }

    /// <summary>The parent of a path made by <see cref="Full"/>: <c>C:\</c> for <c>C:\src</c>; null at a drive root
    /// or at a share (<c>\\server\share</c>).</summary>
    public static string? Parent(string full)
    {
        string trimmed = full.TrimEnd('\\', '/');
        bool unc = IsUnc(trimmed);
        string[] parts = (unc ? trimmed[2..] : trimmed).Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        int root = unc ? 2 : 1;
        if (parts.Length <= root)
        {
            return null;
        }

        string parent = (unc ? @"\\" : string.Empty) + string.Join('\\', parts[..^1]);
        return parts.Length - 1 == 1 && !unc ? parent + @"\" : parent;
    }

    /// <summary>The last segment of a path made by <see cref="Full"/>; the path itself at a root.</summary>
    public static string Name(string full)
    {
        string trimmed = full.TrimEnd('\\', '/');
        int separator = trimmed.LastIndexOfAny(['\\', '/']);
        return separator < 0 || Parent(full) is null ? full : trimmed[(separator + 1)..];
    }
}
