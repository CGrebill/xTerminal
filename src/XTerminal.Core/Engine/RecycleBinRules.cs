using System.Buffers.Binary;
using System.Text;

namespace XTerminal.Core.Engine;

/// <summary>The kind of drive a volume is on, as Windows reports it.</summary>
public enum DriveKind
{
    /// <summary>A fixed local disk.</summary>
    Fixed,

    /// <summary>A removable drive, e.g. a USB stick.</summary>
    Removable,

    /// <summary>A network drive or a share.</summary>
    Network,

    /// <summary>A CD or DVD drive.</summary>
    CdRom,

    /// <summary>A RAM disk.</summary>
    Ram,

    /// <summary>Anything else.</summary>
    Unknown,
}

/// <summary>What Windows says about the volume a path is on (spike S-11).</summary>
/// <param name="Root">The volume's root, or null when it can't be found (a share has none).</param>
/// <param name="Kind">The kind of drive.</param>
/// <param name="BinWorks">True when <c>SHQueryRecycleBin</c> succeeded for the root.</param>
/// <param name="DeleteImmediately">True when the volume is set to delete files at once (<c>NukeOnDelete</c>).</param>
/// <param name="MaxCapacityBytes">The bin's maximum size, or null when it isn't set.</param>
public sealed record VolumeFacts(string? Root, DriveKind Kind, bool BinWorks, bool DeleteImmediately, long? MaxCapacityBytes);

/// <summary>Whether the shell will recycle a path or delete it for good (architecture §3.6, the S-11 rules). Pure code,
/// so it is tested on every OS; Windows only gathers the <see cref="VolumeFacts"/>.</summary>
public static class RecyclePrediction
{
    /// <summary>The longest path the shell recycles; at 260 characters or more it deletes for good (S-11, S-15).</summary>
    public const int MaxPath = 260;

    /// <summary>Decides.</summary>
    /// <param name="facts">The volume's facts.</param>
    /// <param name="fullPath">The absolute path.</param>
    /// <param name="size">The size in bytes, a folder's summed.</param>
    public static RecycleCheck Decide(VolumeFacts facts, string fullPath, long size)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(fullPath);
        if (fullPath.StartsWith(@"\\", StringComparison.Ordinal) || fullPath.StartsWith("//", StringComparison.Ordinal))
        {
            return new(false, "a network share has no Recycle Bin");
        }

        return facts.Kind switch
        {
            DriveKind.Network => new(false, "a network drive has no Recycle Bin"),
            DriveKind.CdRom => new(false, "a CD or DVD drive has no Recycle Bin"),
            DriveKind.Ram => new(false, "a RAM drive has no Recycle Bin"),
            DriveKind.Removable => new(false, "a removable drive has no Recycle Bin"),
            _ when facts.Root is null || !facts.BinWorks => new(false, "the drive has no Recycle Bin"),
            _ when facts.DeleteImmediately => new(false, "the drive is set to delete files at once"),
            _ when facts.MaxCapacityBytes is long max && size > max => new(false, "it is bigger than the Recycle Bin can hold"),
            _ when fullPath.Length >= MaxPath => new(false, "the path is 260 characters or longer"),
            _ => new(true, null),
        };
    }
}

/// <summary>A <c>$I</c> record of the Recycle Bin: where an item came from (spike S-11).</summary>
public static class RecycleBinRecord
{
    /// <summary>Parses a record. Version 1 (Vista to 8.1): header, size, FILETIME, 260 UTF-16 characters. Version 2
    /// (Windows 10 and later): header, size, FILETIME, the length in characters with the null, then the path.</summary>
    /// <param name="record">The record's bytes.</param>
    /// <returns>The original path, the size and when it was deleted; null when the bytes aren't a record.</returns>
    public static (string OriginalPath, long Size, DateTime DeletedUtc)? Parse(ReadOnlySpan<byte> record)
    {
        if (record.Length < 24)
        {
            return null;
        }

        long version = BinaryPrimitives.ReadInt64LittleEndian(record);
        long size = BinaryPrimitives.ReadInt64LittleEndian(record[8..]);
        long fileTime = BinaryPrimitives.ReadInt64LittleEndian(record[16..]);
        ReadOnlySpan<byte> path;
        if (version == 1)
        {
            path = record[24..Math.Min(record.Length, 24 + 520)];
        }
        else if (version == 2 && record.Length >= 28)
        {
            int chars = BinaryPrimitives.ReadInt32LittleEndian(record[24..]);
            if (chars < 0 || chars > 32768)
            {
                return null;
            }

            path = record[28..Math.Min(record.Length, 28 + (chars * 2))];
        }
        else
        {
            return null;
        }

        if (fileTime < 0 || fileTime > DateTime.MaxValue.ToFileTimeUtc())
        {
            return null;
        }

        string text = Encoding.Unicode.GetString(path[..(path.Length & ~1)]);
        int nul = text.IndexOf('\0', StringComparison.Ordinal);
        return (nul >= 0 ? text[..nul] : text, size, DateTime.FromFileTimeUtc(fileTime));
    }

    /// <summary>Builds a version 2 record, as Windows 10 writes it: for tests and fakes.</summary>
    /// <param name="originalPath">The original path.</param>
    /// <param name="size">The size in bytes.</param>
    /// <param name="deletedUtc">When it was deleted.</param>
    public static byte[] BuildVersion2(string originalPath, long size, DateTime deletedUtc)
    {
        ArgumentNullException.ThrowIfNull(originalPath);
        byte[] name = Encoding.Unicode.GetBytes(originalPath + "\0");
        byte[] record = new byte[28 + name.Length];
        BinaryPrimitives.WriteInt64LittleEndian(record, 2);
        BinaryPrimitives.WriteInt64LittleEndian(record.AsSpan(8), size);
        BinaryPrimitives.WriteInt64LittleEndian(record.AsSpan(16), deletedUtc.ToFileTimeUtc());
        BinaryPrimitives.WriteInt32LittleEndian(record.AsSpan(24), originalPath.Length + 1);
        name.CopyTo(record, 28);
        return record;
    }
}
