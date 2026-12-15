using System.Runtime.InteropServices;
using XTerminal.Core.Engine;

namespace XTerminal.Platform.Windows;

/// <summary>Where the known folders are on this PC (architecture §2.5; build plan 6.4): <c>SHGetKnownFolderPath</c>, which
/// follows redirection (OneDrive). The host reads it once, when it is built. A folder Windows can't give is null; it never
/// throws.</summary>
public sealed class WindowsKnownFolders : IKnownFolders
{
    /// <summary>FOLDERID_Desktop.</summary>
    private static readonly Guid Desktop = new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641");

    /// <summary>FOLDERID_Downloads.</summary>
    private static readonly Guid Downloads = new("374DE290-123F-4565-9164-39C4925E467B");

    /// <inheritdoc/>
    public string? Find(KnownFolder folder) => folder switch
    {
        KnownFolder.Desktop => Read(Desktop),
        KnownFolder.Downloads => Read(Downloads),
        _ => null,
    };

    private static unsafe string? Read(Guid id)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        char* path = null;
        try
        {
            int result = Native.SHGetKnownFolderPath(id, Native.KfFlagDefault, IntPtr.Zero, out path);
            return result == 0 && path is not null ? new string(path) : null;
        }
#pragma warning disable CA1031 // The known folders are optional: a failure leaves the word unbound, never the host unbuilt.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
        finally
        {
            // SHGetKnownFolderPath allocates the string with CoTaskMemAlloc, even when it fails.
            Marshal.FreeCoTaskMem((IntPtr)path);
        }
    }
}
