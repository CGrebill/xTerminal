using System.Globalization;

namespace XTerminal.Modules.Files;

/// <summary>Lexical Windows path rules for the files commands: paths arrive absolute from the binder, and Core's own
/// helper isn't visible to modules (§2.3).</summary>
internal static class PathParts
{
    /// <summary>The last part of a path: <c>README.md</c>, or the path itself at a root.</summary>
    public static string Name(string path)
    {
        string trimmed = path.TrimEnd('\\');
        int slash = trimmed.LastIndexOf('\\');
        return slash < 0 || Parent(path) is null ? trimmed : trimmed[(slash + 1)..];
    }

    /// <summary>The folder a path is in, or null at a drive root or a share.</summary>
    public static string? Parent(string path)
    {
        bool unc = path.StartsWith(@"\\", StringComparison.Ordinal);
        string[] parts = path.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length <= (unc ? 2 : 1))
        {
            return null;
        }

        string parent = (unc ? @"\\" : string.Empty) + string.Join('\\', parts[..^1]);
        return !unc && parts.Length == 2 ? parent + @"\" : parent;
    }

    /// <summary>A name inside a folder.</summary>
    public static string Combine(string folder, string name) => folder.TrimEnd('\\') + @"\" + name;

    /// <summary>True when the paths name the same item (Windows names ignore case).</summary>
    public static bool Same(string a, string b) => string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>True when <paramref name="path"/> is <paramref name="folder"/> or inside it.</summary>
    public static bool IsUnder(string path, string folder) =>
        Same(path, folder) || path.StartsWith(folder.TrimEnd('\\') + @"\", StringComparison.OrdinalIgnoreCase);

    /// <summary>A count with its noun: <c>1 file</c>, <c>3 files</c>.</summary>
    public static string Count(int count, string noun) =>
        string.Create(CultureInfo.InvariantCulture, $"{count} {noun}{(count == 1 ? string.Empty : "s")}");

    /// <summary>A size in plain units: <c>512 bytes</c>, <c>38 MB</c>.</summary>
    public static string Size(long bytes)
    {
        string[] units = ["KB", "MB", "GB", "TB"];
        if (bytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes} {(bytes == 1 ? "byte" : "bytes")}");
        }

        double value = bytes;
        int unit = -1;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{(value < 10 ? Math.Round(value, 1) : Math.Round(value))} {units[unit]}");
    }
}
