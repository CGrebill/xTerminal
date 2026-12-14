using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace XTerminal.Spikes.WinProcess;

internal sealed record BinEntry(string InfoPath, string DataPath, string OriginalPath, long Size, DateTime Deleted);

internal sealed record Prediction(bool CanRecycle, string Reason, string Facts);

/// <summary>Recycle Bin access for S-11: the shell's delete, the $I/$R records, two ways to restore, and the prediction.</summary>
internal static unsafe class RecycleBin
{
    /// <summary>
    /// Parses a $I record. Version 1 (Vista to 8.1): header, size, FILETIME, 260 UTF-16 chars.
    /// Version 2 (Windows 10+): header, size, FILETIME, a 4-byte length in chars (with the null), the path.
    /// </summary>
    public static (string Path, long Size, DateTime Deleted)? ParseInfo(ReadOnlySpan<byte> b)
    {
        if (b.Length < 24)
        {
            return null;
        }

        long version = BinaryPrimitives.ReadInt64LittleEndian(b);
        long size = BinaryPrimitives.ReadInt64LittleEndian(b[8..]);
        DateTime deleted = DateTime.FromFileTimeUtc(BinaryPrimitives.ReadInt64LittleEndian(b[16..]));
        ReadOnlySpan<byte> path;
        if (version == 1)
        {
            path = b[24..Math.Min(b.Length, 24 + 520)];
        }
        else if (version == 2 && b.Length >= 28)
        {
            int chars = BinaryPrimitives.ReadInt32LittleEndian(b[24..]);
            path = b[28..Math.Min(b.Length, 28 + (chars * 2))];
        }
        else
        {
            return null;
        }

        string text = Encoding.Unicode.GetString(path);
        int nul = text.IndexOf('\0', StringComparison.Ordinal);
        return (nul >= 0 ? text[..nul] : text, size, deleted);
    }

    /// <summary>A version 2 record, for the self-test.</summary>
    public static byte[] BuildInfoV2(string path, long size, DateTime deletedUtc)
    {
        byte[] name = Encoding.Unicode.GetBytes(path + "\0");
        byte[] b = new byte[28 + name.Length];
        BinaryPrimitives.WriteInt64LittleEndian(b, 2);
        BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(8), size);
        BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(16), deletedUtc.ToFileTimeUtc());
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(24), path.Length + 1);
        name.CopyTo(b, 28);
        return b;
    }

    public static string? VolumeRoot(string path)
    {
        char* buffer = stackalloc char[1024];
        return Native.GetVolumePathNameW(path, buffer, 1024) ? new string(buffer) : null;
    }

    public static string? BinFolder(string path)
    {
        string? root = VolumeRoot(path);
        string? sid = WindowsIdentity.GetCurrent().User?.Value;
        if (root is null || sid is null || root.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return null;
        }

        string folder = Path.Combine(root, "$Recycle.Bin", sid);
        return Directory.Exists(folder) ? folder : null;
    }

    /// <summary>Finds the bin entries whose original path is <paramref name="originalPath"/>.</summary>
    public static List<BinEntry> Find(string originalPath)
    {
        var found = new List<BinEntry>();
        string? folder = BinFolder(originalPath);
        if (folder is null)
        {
            return found;
        }

        foreach (string info in Directory.EnumerateFiles(folder, "$I*"))
        {
            (string Path, long Size, DateTime Deleted)? parsed;
            try
            {
                parsed = ParseInfo(File.ReadAllBytes(info));
            }
            catch (IOException)
            {
                continue;
            }

            if (parsed is { } p && string.Equals(p.Path, originalPath, StringComparison.OrdinalIgnoreCase))
            {
                string data = Path.Combine(folder, "$R" + Path.GetFileName(info)[2..]);
                found.Add(new BinEntry(info, data, p.Path, p.Size, p.Deleted));
            }
        }

        return found;
    }

    /// <summary>The shell's delete with undo (Recycle Bin), no UI. It may fall back to a permanent delete silently; that's what S-11 observes.</summary>
    public static (int Code, bool Aborted) Recycle(string path)
    {
        IntPtr from = Marshal.StringToHGlobalUni(path + "\0");
        try
        {
            var op = new ShFileOpStructW
            {
                Func = Native.FoDelete,
                From = from,
                Flags = Native.FofAllowUndo | Native.FofNoConfirmation | Native.FofNoErrorUi | Native.FofSilent,
            };
            int code = Native.SHFileOperationW(ref op);
            return (code, op.AnyOperationsAborted != 0);
        }
        finally
        {
            Marshal.FreeHGlobal(from);
        }
    }

    /// <summary>Restore by moving $R back to the original path and deleting $I.</summary>
    public static void RestoreByMove(BinEntry entry)
    {
        if (Directory.Exists(entry.DataPath))
        {
            Directory.Move(entry.DataPath, entry.OriginalPath);
        }
        else
        {
            File.Move(entry.DataPath, entry.OriginalPath);
        }

        File.Delete(entry.InfoPath);
    }

    /// <summary>Restore through the shell: Shell.Application, Recycle Bin folder (10), the item's "undelete" verb.</summary>
    public static string RestoreByShellVerb(BinEntry entry)
    {
        string result = "item not found in the shell's Recycle Bin view";
        var thread = new Thread(() =>
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("Shell.Application") ?? throw new InvalidOperationException("no Shell.Application");
                dynamic shell = Activator.CreateInstance(shellType)!;
                dynamic bin = shell.NameSpace(10);
                dynamic items = bin.Items();
                int count = items.Count;
                for (int i = 0; i < count; i++)
                {
                    dynamic item = items.Item(i);
                    string itemPath = item.Path;
                    string originalFolder = bin.GetDetailsOf(item, 1);
                    bool byPath = string.Equals(itemPath, entry.DataPath, StringComparison.OrdinalIgnoreCase);
                    bool byOrigin = string.Equals(originalFolder, Path.GetDirectoryName(entry.OriginalPath), StringComparison.OrdinalIgnoreCase)
                        && string.Equals((string)item.Name, Path.GetFileName(entry.OriginalPath), StringComparison.OrdinalIgnoreCase);
                    if (byPath || byOrigin)
                    {
                        item.InvokeVerb("undelete");
                        result = $"invoked \"undelete\" (matched by {(byPath ? "$R path" : "original folder and name")})";
                        break;
                    }
                }
            }
#pragma warning disable CA1031 // An STA thread must never take the harness down.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                result = $"{ex.GetType().Name}: {ex.Message}";
            }
        })
        { IsBackground = true, Name = "shell restore" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(30));
        return result;
    }

    /// <summary>Removes a test item from the bin for good.</summary>
    public static void Purge(BinEntry entry)
    {
        if (Directory.Exists(entry.DataPath))
        {
            Directory.Delete(entry.DataPath, recursive: true);
        }
        else if (File.Exists(entry.DataPath))
        {
            File.Delete(entry.DataPath);
        }

        if (File.Exists(entry.InfoPath))
        {
            File.Delete(entry.InfoPath);
        }
    }

    /// <summary>
    /// The `IRecycleBin.CanRecycle(path, size)` candidate under test (§3.6): UNC, network, removable,
    /// CD and RAM drives can't; otherwise the volume needs a working bin (SHQueryRecycleBin), no
    /// "don't move files to the Recycle Bin" setting, room for the size, and a path under MAX_PATH.
    /// </summary>
    public static Prediction Predict(string path, long size)
    {
        string full = Path.GetFullPath(path);
        if (full.StartsWith(@"\\", StringComparison.Ordinal) && !full.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            return new Prediction(false, "UNC path", "UNC");
        }

        string? root = VolumeRoot(full);
        if (root is null)
        {
            return new Prediction(false, "volume unknown", Native.LastError());
        }

        uint type = Native.GetDriveTypeW(root);
        string typeName = type switch
        {
            Native.DriveRemovable => "removable",
            Native.DriveFixed => "fixed",
            Native.DriveRemote => "network",
            Native.DriveCdRom => "cd",
            Native.DriveRamDisk => "ram",
            _ => $"type {type}",
        };
        var info = new ShQueryRbInfo { Size = (uint)sizeof(ShQueryRbInfo) };
        int hr = Native.SHQueryRecycleBinW(root, ref info);
        (int? nuke, long? capacityMb) = VolumeSettings(root);
        string facts = $"{root} {typeName} {FileSystem(root)}; SHQueryRecycleBin hr=0x{hr:X8} items={info.NumItems}; " +
            $"NukeOnDelete={nuke?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unset"}; MaxCapacity={(capacityMb is null ? "unset" : capacityMb + " MB")}";
        if (type is Native.DriveRemote or Native.DriveCdRom or Native.DriveRamDisk)
        {
            return new Prediction(false, $"{typeName} drive", facts);
        }

        if (type == Native.DriveRemovable)
        {
            return new Prediction(false, "removable drive", facts);
        }

        if (hr < 0)
        {
            return new Prediction(false, "no Recycle Bin on the volume", facts);
        }

        if (nuke == 1)
        {
            return new Prediction(false, "volume set to delete immediately", facts);
        }

        if (capacityMb is long mb && size > mb * 1024 * 1024)
        {
            return new Prediction(false, "bigger than the bin's maximum size", facts);
        }

        if (full.Length >= 260)
        {
            return new Prediction(false, "path longer than MAX_PATH", facts);
        }

        return new Prediction(true, "local volume with a bin", facts);
    }

    public static (int? Nuke, long? CapacityMb) VolumeSettings(string root)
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

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\" + volume[open..(close + 1)]);
        return (key?.GetValue("NukeOnDelete") as int?, key?.GetValue("MaxCapacity") is int capacity ? capacity : null);
    }

    public static string FileSystem(string root)
    {
        char* name = stackalloc char[64];
        return Native.GetVolumeInformationW(root, null, 0, out _, out _, out _, name, 64) ? new string(name) : "?";
    }

    /// <summary>Marks a file sparse so it can have a large logical size without using the disk.</summary>
    public static bool MakeSparse(FileStream stream) =>
        Native.DeviceIoControl(stream.SafeFileHandle.DangerousGetHandle(), Native.FsctlSetSparse, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);
}
