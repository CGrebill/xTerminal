using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Platform.Windows;

/// <summary>A recycled item as the bin holds it: its <c>$I</c> record, its <c>$R</c> data and where it came from.</summary>
/// <param name="InfoPath">The <c>$I</c> record's path.</param>
/// <param name="DataPath">The <c>$R</c> file or folder's path.</param>
/// <param name="OriginalPath">Where it was.</param>
/// <param name="DeletedUtc">When it was deleted.</param>
internal sealed record BinItem(string InfoPath, string DataPath, string OriginalPath, DateTime DeletedUtc);

/// <summary>The Windows Recycle Bin (architecture §2.5, §3.6; build plan 5.4), ported from spike S-11
/// (<c>spikes/WinProcess/RecycleBin.cs</c>). It only gathers the volume's facts and calls the shell; whether a path can
/// be recycled is decided by <see cref="RecyclePrediction"/> in Core. After the shell's delete it looks for the
/// <c>$I</c> record: none means the shell deleted the item for good (D-083 item 11). A restore moves <c>$R</c> back and
/// deletes <c>$I</c>; the shell's "undelete" verb is not used.</summary>
public sealed class WindowsRecycleBin : IRecycleBin
{
    /// <inheritdoc/>
    public ValueTask<RecycleCheck> CanRecycleAsync(string path, long size, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);
        cancellationToken.ThrowIfCancellationRequested();
        string full = Path.GetFullPath(path);
        return ValueTask.FromResult(RecyclePrediction.Decide(Facts(full), full, size));
    }

    /// <inheritdoc/>
    public async ValueTask<RecycleOutcome> RecycleAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);
        cancellationToken.ThrowIfCancellationRequested();
        string full = Path.GetFullPath(path);
        return await Task.Run(() => Recycle(full), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public ValueTask<UndoCheck> CanRestoreAsync(string record, string originalPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(originalPath);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(CanRestore(record, originalPath));
    }

    /// <inheritdoc/>
    public async ValueTask RestoreAsync(string record, string originalPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(originalPath);
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Run(() => Restore(record, originalPath), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>What Windows says about the volume of <paramref name="fullPath"/>.</summary>
    /// <param name="fullPath">An absolute path.</param>
    internal static VolumeFacts Facts(string fullPath)
    {
        if (fullPath.StartsWith(@"\\", StringComparison.Ordinal) && !fullPath.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            return new VolumeFacts(null, DriveKind.Network, BinWorks: false, DeleteImmediately: false, MaxCapacityBytes: null);
        }

        string? root = VolumeRoot(fullPath);
        if (root is null)
        {
            return new VolumeFacts(null, DriveKind.Unknown, BinWorks: false, DeleteImmediately: false, MaxCapacityBytes: null);
        }

        DriveKind kind = Native.GetDriveTypeW(root) switch
        {
            Native.DriveFixed => DriveKind.Fixed,
            Native.DriveRemovable => DriveKind.Removable,
            Native.DriveRemote => DriveKind.Network,
            Native.DriveCdRom => DriveKind.CdRom,
            Native.DriveRamDisk => DriveKind.Ram,
            _ => DriveKind.Unknown,
        };
        var info = new ShQueryRbInfo { Size = (uint)Marshal.SizeOf<ShQueryRbInfo>() };
        int hr = Native.SHQueryRecycleBinW(root, ref info);
        (int? nuke, long? capacityMegabytes) = VolumeSettings(root);
        return new VolumeFacts(root, kind, BinWorks: hr >= 0, DeleteImmediately: nuke == 1, capacityMegabytes * 1024 * 1024);
    }

    /// <summary>The root of the volume a path is on (<c>C:\</c>, or a mount point), or null.</summary>
    /// <param name="path">A path.</param>
    internal static unsafe string? VolumeRoot(string path)
    {
        char* buffer = stackalloc char[1024];
        return Native.GetVolumePathNameW(path, buffer, 1024) ? new string(buffer) : null;
    }

    /// <summary>This user's bin folder on the volume of <paramref name="path"/> (<c>C:\$Recycle.Bin\&lt;SID&gt;</c>),
    /// whether or not it exists yet; null on a share.</summary>
    /// <param name="path">An absolute path.</param>
    internal static string? BinFolder(string path)
    {
        string? root = VolumeRoot(path);
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        string? sid = identity.User?.Value;
        return root is null || sid is null || root.StartsWith(@"\\", StringComparison.Ordinal)
            ? null
            : Path.Combine(root, "$Recycle.Bin", sid);
    }

    /// <summary>The bin items whose original path is <paramref name="originalPath"/>, newest first.</summary>
    /// <param name="originalPath">Where the items were.</param>
    internal static IReadOnlyList<BinItem> Find(string originalPath)
    {
        string? folder = BinFolder(originalPath);
        if (folder is null || !Directory.Exists(folder))
        {
            return [];
        }

        return [.. Directory.EnumerateFiles(folder, "$I*")
            .Select(Read)
            .OfType<BinItem>()
            .Where(item => SamePath(item.OriginalPath, originalPath))
            .OrderByDescending(item => item.DeletedUtc)];
    }

    /// <summary>Looks for the <c>$I</c> record the shell wrote for <paramref name="originalPath"/> during a delete: one
    /// that wasn't there before (<paramref name="before"/>) and was deleted at or after <paramref name="startedUtc"/>.</summary>
    /// <param name="originalPath">The path the shell deleted.</param>
    /// <param name="before">The <c>$I</c> paths that were in the bin folder before the delete.</param>
    /// <param name="startedUtc">When the delete started.</param>
    /// <returns>The record's path, or null when the bin didn't keep the item.</returns>
    internal static string? FindRecord(string originalPath, IReadOnlySet<string> before, DateTime startedUtc)
    {
        // FILETIME and DateTime.UtcNow both read the system clock, but allow for rounding in the record.
        DateTime since = startedUtc - TimeSpan.FromSeconds(1);
        return Find(originalPath)
            .FirstOrDefault(item => !before.Contains(item.InfoPath) && item.DeletedUtc >= since)?.InfoPath;
    }

    /// <summary>What the delete did: recycled when a record was found, otherwise deleted for good (D-083 item 11).</summary>
    /// <param name="record">The record <see cref="FindRecord"/> found, or null.</param>
    internal static RecycleOutcome Outcome(string? record) => record is null
        ? new RecycleOutcome(DeleteOutcome.DeletedPermanently, null)
        : new RecycleOutcome(DeleteOutcome.Recycled, record);

    /// <summary>True when two paths name the same place: equal ignoring case, also when one spells a folder with its
    /// short 8.3 name (<c>RUNNER~1</c>) and the other with its long name, as the shell may write it in a record.</summary>
    /// <param name="a">A path.</param>
    /// <param name="b">Another path.</param>
    internal static bool SamePath(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
        || string.Equals(LongPath(a), LongPath(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>A path with its parent folder spelled out in long names, when the parent exists.</summary>
    /// <param name="path">An absolute path.</param>
    internal static unsafe string LongPath(string path)
    {
        string? parent = Path.GetDirectoryName(path);
        if (parent is null)
        {
            return path;
        }

        char* buffer = stackalloc char[1024];
        uint length = Native.GetLongPathNameW(parent, buffer, 1024);
        return length is > 0 and < 1024 ? Path.Combine(new string(buffer, 0, (int)length), Path.GetFileName(path)) : path;
    }

    /// <summary>Removes a bin item for good: for tests, which must leave the bin as they found it.</summary>
    /// <param name="item">The item.</param>
    internal static void Purge(BinItem item)
    {
        if (Directory.Exists(item.DataPath))
        {
            Directory.Delete(item.DataPath, recursive: true);
        }
        else if (File.Exists(item.DataPath))
        {
            File.Delete(item.DataPath);
        }

        if (File.Exists(item.InfoPath))
        {
            File.Delete(item.InfoPath);
        }
    }

    /// <summary>Reads a <c>$I</c> record, or null when it can't be read or isn't one.</summary>
    /// <param name="infoPath">The record's path.</param>
    internal static BinItem? Read(string infoPath)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(infoPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        if (RecycleBinRecord.Parse(bytes) is not { } parsed)
        {
            return null;
        }

        string folder = Path.GetDirectoryName(infoPath) ?? string.Empty;
        string data = Path.Combine(folder, "$R" + Path.GetFileName(infoPath)[2..]);
        return new BinItem(infoPath, data, parsed.OriginalPath, parsed.DeletedUtc);
    }

    private static RecycleOutcome Recycle(string fullPath)
    {
        if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
        {
            throw new FileNotFoundException($"There is no file or folder {fullPath}.", fullPath);
        }

        string? folder = BinFolder(fullPath);
        HashSet<string> before = folder is not null && Directory.Exists(folder)
            ? new HashSet<string>(Directory.EnumerateFiles(folder, "$I*"), StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        DateTime started = DateTime.UtcNow;
        int code = Shell(fullPath);
        if (File.Exists(fullPath) || Directory.Exists(fullPath))
        {
            throw code switch
            {
                5 => (Exception)new UnauthorizedAccessException($"Windows refused to delete {fullPath}."),
                32 or 33 => new IOException($"{fullPath} is in use.", unchecked((int)0x80070000) | code),
                _ => new IOException($"Windows didn't delete it (shell error 0x{code:X}).", unchecked((int)0x80004005)),
            };
        }

        return Outcome(FindRecord(fullPath, before, started));
    }

    /// <summary>The shell's delete with undo (the Recycle Bin), with no UI. The shell may still delete for good
    /// silently; that is what <see cref="FindRecord"/> catches.</summary>
    private static int Shell(string fullPath)
    {
        IntPtr from = Marshal.StringToHGlobalUni(fullPath + "\0");
        try
        {
            var operation = new ShFileOpStructW
            {
                Func = Native.FoDelete,
                From = from,
                Flags = Native.FofAllowUndo | Native.FofNoConfirmation | Native.FofNoErrorUi | Native.FofSilent,
            };
            return Native.SHFileOperationW(ref operation);
        }
        finally
        {
            Marshal.FreeHGlobal(from);
        }
    }

    private static UndoCheck CanRestore(string record, string originalPath)
    {
        if (Read(record) is not { } item || !(File.Exists(item.DataPath) || Directory.Exists(item.DataPath)))
        {
            return new UndoCheck(false, "It is no longer in the Recycle Bin.");
        }

        if (!SamePath(item.OriginalPath, originalPath))
        {
            return new UndoCheck(false, "The Recycle Bin's record names another place.");
        }

        if (File.Exists(originalPath) || Directory.Exists(originalPath))
        {
            return new UndoCheck(false, $"Something else is at {originalPath} now.");
        }

        string? parent = Path.GetDirectoryName(originalPath);
        return parent is not null && !Directory.Exists(parent)
            ? new UndoCheck(false, $"The folder {parent} is gone.")
            : new UndoCheck(true, null);
    }

    private static void Restore(string record, string originalPath)
    {
        BinItem item = Read(record) ?? throw new FileNotFoundException("The item is no longer in the Recycle Bin.", record);
        if (Directory.Exists(item.DataPath))
        {
            Directory.Move(item.DataPath, originalPath);
        }
        else
        {
            File.Move(item.DataPath, originalPath);
        }

        File.Delete(item.InfoPath);
    }

    /// <summary>The bin's settings for a volume: <c>NukeOnDelete</c> and <c>MaxCapacity</c> (in MB), from
    /// <c>HKCU\…\BitBucket\Volume\{guid}</c>.</summary>
    private static unsafe (int? Nuke, long? CapacityMegabytes) VolumeSettings(string root)
    {
        char* buffer = stackalloc char[64];
        if (!Native.GetVolumeNameForVolumeMountPointW(root, buffer, 64))
        {
            return (null, null);
        }

        string volume = new(buffer);
        int open = volume.IndexOf('{', StringComparison.Ordinal);
        int close = volume.IndexOf('}', StringComparison.Ordinal);
        if (open < 0 || close < open)
        {
            return (null, null);
        }

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\" + volume[open..(close + 1)]);
        return (key?.GetValue("NukeOnDelete") as int?, key?.GetValue("MaxCapacity") is int capacity ? capacity : null);
    }
}
