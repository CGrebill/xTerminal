namespace XTerminal.App;

/// <summary>Where xTerminal keeps its data (architecture §10.2; D-040, OP-14): the undo journal and its blobs for now.
/// Nothing is written at start; folders are created on the first write.</summary>
internal static class DataLocation
{
    /// <summary>The data folder for <c>--data &lt;path&gt;</c>, or the default when it wasn't given.</summary>
    /// <param name="option">The value of <c>--data</c>, or null.</param>
    /// <param name="error">Why the value can't be used, or null.</param>
    /// <returns>The folder's full path, or null with <paramref name="error"/> set.</returns>
    public static string? Resolve(string? option, out string? error)
    {
        error = null;
        if (option is null)
        {
            return Default(AppContext.BaseDirectory);
        }

        string full;
        try
        {
            // A relative path is taken from the current folder.
            full = Path.GetFullPath(option);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = $"--data needs a folder: {e.Message}";
            return null;
        }

        if (File.Exists(full))
        {
            error = "--data needs a folder, and " + full + " is a file.";
            return null;
        }

        return full;
    }

    /// <summary>The default: the installed layout (the exe in a folder named <c>app</c>) uses <c>..\data</c>, as the
    /// installer creates it (D-040). A development build uses <c>artifacts\devdata</c> in the repository that holds
    /// <c>xTerminal.slnx</c>, or <c>%LOCALAPPDATA%\xTerminal\devdata</c> when there is none (OP-14).</summary>
    /// <param name="exeFolder">The folder of xTerminal.exe.</param>
    public static string Default(string exeFolder)
    {
        var exe = new DirectoryInfo(exeFolder);
        if (string.Equals(exe.Name, "app", StringComparison.OrdinalIgnoreCase) && exe.Parent is { } install)
        {
            return Path.Combine(install.FullName, "data");
        }

        for (DirectoryInfo? folder = exe; folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "xTerminal.slnx")))
            {
                return Path.Combine(folder.FullName, "artifacts", "devdata");
            }
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "xTerminal", "devdata");
    }
}
