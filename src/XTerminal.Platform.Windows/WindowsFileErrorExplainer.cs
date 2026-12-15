using System.Diagnostics;
using System.Globalization;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Platform.Windows;

/// <summary>The Windows file-error explainer (architecture §3.9; build plan 5.4). It wraps Core's
/// <see cref="BasicFileErrorExplainer"/> and adds what only Windows can tell: which programs hold a file in use (the
/// Restart Manager), whether a refused file is read-only, and names that are too long. No suggestions yet: stopping a
/// process and running a block again arrive with S5 and S8.</summary>
public sealed class WindowsFileErrorExplainer : BasicFileErrorExplainer
{
    private const int _sharingViolation = unchecked((int)0x80070020);
    private const int _lockViolation = unchecked((int)0x80070021);
    private const int _fileNameTooLong = unchecked((int)0x800700CE);

    /// <inheritdoc/>
    public override CommandException Explain(Exception failure, string path, FileVerb verb)
    {
        ArgumentNullException.ThrowIfNull(failure);
        ArgumentNullException.ThrowIfNull(path);
        CommandException basic = base.Explain(failure, path, verb);
        switch (failure)
        {
            case IOException { HResult: _sharingViolation or _lockViolation }:
                IReadOnlyList<(int Id, string Name)> holders = RestartManager.Holders(path);
                return holders.Count == 0
                    ? basic
                    : new CommandException(basic.Message, "files.in-use", HoldersHint(holders));
            case UnauthorizedAccessException when IsReadOnly(path):
                return new CommandException(basic.Message.Replace("access is denied", "it is read-only", StringComparison.Ordinal),
                    "files.read-only", "Clear its read-only attribute first, if you mean to change it.");
            case IOException { HResult: _fileNameTooLong }:
                return new CommandException(basic.Message, "files.path-too-long", "Use a shorter name, or a folder closer to the drive's root.");
            default:
                return basic;
        }
    }

    /// <summary>"Notepad (process 1234) has it open. Close it, then try again."</summary>
    /// <param name="holders">The processes holding the file.</param>
    internal static string HoldersHint(IReadOnlyList<(int Id, string Name)> holders)
    {
        string names = string.Join(", ", holders.Select(h => string.Create(CultureInfo.InvariantCulture, $"{h.Name} (process {h.Id})")));
        return holders.Count == 1
            ? $"{names} has it open. Close it, then try again."
            : $"{names} have it open. Close them, then try again.";
    }

    private static bool IsReadOnly(string path)
    {
        try
        {
            return File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

/// <summary>The Restart Manager's list of the processes that hold a file (<c>RmGetList</c>). Any failure gives an empty
/// list: an explanation never throws.</summary>
internal static class RestartManager
{
    /// <summary>The processes holding <paramref name="path"/>, by id and name; empty when none or when it can't tell.</summary>
    /// <param name="path">A file.</param>
    public static IReadOnlyList<(int Id, string Name)> Holders(string path)
    {
        try
        {
            return Query(path);
        }
#pragma warning disable CA1031 // The Restart Manager only adds detail to an explanation; its failure must not replace it.
        catch (Exception)
#pragma warning restore CA1031
        {
            return [];
        }
    }

    private static unsafe List<(int Id, string Name)> Query(string path)
    {
        char* key = stackalloc char[Native.RmSessionKeyLength];
        if (Native.RmStartSession(out uint session, 0, key) != Native.ErrorSuccess)
        {
            return [];
        }

        try
        {
            fixed (char* name = path)
            {
                IntPtr* files = stackalloc IntPtr[1];
                files[0] = (IntPtr)name;
                if (Native.RmRegisterResources(session, 1, files, 0, IntPtr.Zero, 0, IntPtr.Zero) != Native.ErrorSuccess)
                {
                    return [];
                }
            }

            uint count = 0;
            int result = Native.RmGetList(session, out uint needed, ref count, null, out _);
            for (int attempt = 0; result == Native.ErrorMoreData && attempt < 3; attempt++)
            {
                count = needed;
                var infos = new RmProcessInfo[count];
                fixed (RmProcessInfo* list = infos)
                {
                    result = Native.RmGetList(session, out needed, ref count, list, out _);
                    if (result == Native.ErrorSuccess)
                    {
                        var holders = new List<(int Id, string Name)>((int)count);
                        for (int i = 0; i < count; i++)
                        {
                            int id = (int)list[i].Process.ProcessId;
                            string app = new(list[i].AppName);
                            holders.Add((id, app.Length > 0 ? app : ProcessName(id)));
                        }

                        return holders;
                    }
                }
            }

            return [];
        }
        finally
        {
            _ = Native.RmEndSession(session);
        }
    }

    private static string ProcessName(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return process.ProcessName;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return "A program";
        }
    }
}
