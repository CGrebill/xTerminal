using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>The file system writes the effects service makes (architecture §2.5, §3.5). Only Core calls it: commands
/// change files through <see cref="IEffects"/>. Paths are absolute Windows paths. Default:
/// <see cref="PhysicalFileOperations"/>.</summary>
public interface IFileOperations
{
    /// <summary>Creates one folder; its parent exists.</summary>
    /// <param name="path">The folder.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask CreateFolderAsync(string path, CancellationToken cancellationToken);

    /// <summary>Copies one file.</summary>
    /// <param name="source">The file.</param>
    /// <param name="destination">The copy's path.</param>
    /// <param name="overwrite">True to replace a file that is there.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask CopyFileAsync(string source, string destination, bool overwrite, CancellationToken cancellationToken);

    /// <summary>Moves a file or a folder.</summary>
    /// <param name="source">The file or folder.</param>
    /// <param name="destination">Its new path.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <exception cref="IOException">With <see cref="Exception.HResult"/> <c>0x80070011</c> when the destination is
    /// on another volume.</exception>
    ValueTask MoveAsync(string source, string destination, CancellationToken cancellationToken);

    /// <summary>Deletes a file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask DeleteFileAsync(string path, CancellationToken cancellationToken);

    /// <summary>Deletes a folder. Links inside are removed, never followed.</summary>
    /// <param name="path">The folder.</param>
    /// <param name="recursive">True to delete its contents too.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask DeleteFolderAsync(string path, bool recursive, CancellationToken cancellationToken);

    /// <summary>Opens a file for reading.</summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask<Stream> OpenReadAsync(string path, CancellationToken cancellationToken);

    /// <summary>Writes a file, replacing what is there.</summary>
    /// <param name="path">The file.</param>
    /// <param name="content">The new content.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask WriteFileAsync(string path, Stream content, CancellationToken cancellationToken);
}

/// <summary>Whether a file or folder can go to the Recycle Bin (architecture §3.6).</summary>
/// <param name="CanRecycle">True when it can.</param>
/// <param name="Reason">Why not, in plain words, or null.</param>
public sealed record RecycleCheck(bool CanRecycle, string? Reason);

/// <summary>What recycling did (architecture §3.6, D-083 item 11).</summary>
/// <param name="Outcome">Recycled, or deleted for good when the bin didn't keep it.</param>
/// <param name="Record">What restores it, opaque to Core (on Windows, the <c>$I</c> record's path); null when it was
/// deleted for good.</param>
public sealed record RecycleOutcome(DeleteOutcome Outcome, string? Record);

/// <summary>The Recycle Bin (architecture §2.5, §3.6). Default: <see cref="NoRecycleBin"/>; Windows has its own.</summary>
public interface IRecycleBin
{
    /// <summary>Whether a file or folder can be recycled.</summary>
    /// <param name="path">The file or folder.</param>
    /// <param name="size">Its size in bytes, a folder's summed.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask<RecycleCheck> CanRecycleAsync(string path, long size, CancellationToken cancellationToken);

    /// <summary>Recycles a file or folder with no UI. It never falls back to a permanent delete on purpose; when the
    /// bin didn't keep it anyway, the outcome says so.</summary>
    /// <param name="path">The file or folder.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask<RecycleOutcome> RecycleAsync(string path, CancellationToken cancellationToken);

    /// <summary>Whether a recycled item can be put back.</summary>
    /// <param name="record">The record from <see cref="RecycleAsync"/>.</param>
    /// <param name="originalPath">Where it was.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask<UndoCheck> CanRestoreAsync(string record, string originalPath, CancellationToken cancellationToken);

    /// <summary>Puts a recycled item back where it was.</summary>
    /// <param name="record">The record from <see cref="RecycleAsync"/>.</param>
    /// <param name="originalPath">Where it was.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    ValueTask RestoreAsync(string record, string originalPath, CancellationToken cancellationToken);
}

/// <summary>A Recycle Bin that never recycles: every delete is permanent, so it needs the user's confirmation.</summary>
public sealed class NoRecycleBin : IRecycleBin
{
    private const string _reason = "no Recycle Bin xTerminal can use here";

    /// <inheritdoc/>
    public ValueTask<RecycleCheck> CanRecycleAsync(string path, long size, CancellationToken cancellationToken) =>
        ValueTask.FromResult(new RecycleCheck(false, _reason));

    /// <inheritdoc/>
    public ValueTask<RecycleOutcome> RecycleAsync(string path, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("There is " + _reason + ".");

    /// <inheritdoc/>
    public ValueTask<UndoCheck> CanRestoreAsync(string record, string originalPath, CancellationToken cancellationToken) =>
        ValueTask.FromResult(new UndoCheck(false, "There is " + _reason + "."));

    /// <inheritdoc/>
    public ValueTask RestoreAsync(string record, string originalPath, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("There is " + _reason + ".");
}

/// <summary>What a file operation was doing when it failed.</summary>
public enum FileVerb
{
    /// <summary>Reading.</summary>
    Read,

    /// <summary>Creating.</summary>
    Create,

    /// <summary>Copying.</summary>
    Copy,

    /// <summary>Moving.</summary>
    Move,

    /// <summary>Renaming.</summary>
    Rename,

    /// <summary>Deleting.</summary>
    Delete,
}

/// <summary>Turns a file system failure into a plain message with a code and a hint (architecture §3.9). Default:
/// <see cref="BasicFileErrorExplainer"/>; Windows adds the processes holding a file.</summary>
public interface IFileErrorExplainer
{
    /// <summary>Explains a failure.</summary>
    /// <param name="failure">The failure.</param>
    /// <param name="path">The file or folder.</param>
    /// <param name="verb">What was being done.</param>
    CommandException Explain(Exception failure, string path, FileVerb verb);
}

/// <summary>Explains failures from their exception types and HResult numbers, with no system calls.</summary>
public class BasicFileErrorExplainer : IFileErrorExplainer
{
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <inheritdoc/>
    public virtual CommandException Explain(Exception failure, string path, FileVerb verb)
    {
        ArgumentNullException.ThrowIfNull(failure);
        ArgumentNullException.ThrowIfNull(path);
        string doing = Verb(verb);
        string name = WindowsPath.Name(path);
        if (failure is CommandException command)
        {
            return command;
        }

        if (IsReserved(name))
        {
            return new CommandException($"xTerminal can't {doing} {path}: {name} is a name Windows reserves for a device.",
                "files.reserved-name", "Pick another name.");
        }

        if (name.Length > 0 && name[^1] is '.' or ' ')
        {
            return new CommandException($"xTerminal can't {doing} {path}: Windows names can't end with a dot or a space.",
                "files.invalid-name", "Pick a name without the dot or space at the end.");
        }

        return failure switch
        {
            FileNotFoundException or DirectoryNotFoundException =>
                new CommandException($"There is no file or folder {path}.", "files.not-found"),
            PathTooLongException =>
                new CommandException($"xTerminal can't {doing} {path}: the path is too long.", "files.path-too-long",
                    "Use a shorter name, or a folder closer to the drive's root."),
            UnauthorizedAccessException =>
                new CommandException($"xTerminal can't {doing} {path}: access is denied.", "files.access-denied",
                    "Check that it isn't read-only and that you may change it."),
            IOException io when io.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021) =>
                new CommandException($"xTerminal can't {doing} {path}: another program is using it.", "files.in-use",
                    "Close the program that has it open, then try again."),
            IOException io when io.HResult is unchecked((int)0x80070050) or unchecked((int)0x800700B7) =>
                new CommandException($"{path} already exists.", "files.already-exists"),
            IOException io when io.HResult is unchecked((int)0x8007007B) =>
                new CommandException($"xTerminal can't {doing} {path}: the name isn't valid on Windows.", "files.invalid-name"),
            _ => new CommandException($"xTerminal couldn't {doing} {path}: {failure.Message}", code: null),
        };
    }

    /// <summary>True for a name Windows reserves for a device (<c>CON</c>, <c>aux.txt</c>).</summary>
    /// <param name="name">A file or folder name.</param>
    public static bool IsReserved(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int dot = name.IndexOf('.', StringComparison.Ordinal);
        return ReservedNames.Contains((dot < 0 ? name : name[..dot]).TrimEnd(' '));
    }

    private static string Verb(FileVerb verb) => verb switch
    {
        FileVerb.Read => "read",
        FileVerb.Create => "create",
        FileVerb.Copy => "copy",
        FileVerb.Move => "move",
        FileVerb.Rename => "rename",
        _ => "delete",
    };
}

/// <summary>File system writes over <c>System.IO</c> (D-089 item 4): BCL only, no P/Invoke (§2.3 rule 2).</summary>
public sealed class PhysicalFileOperations : IFileOperations
{
    /// <summary>ERROR_NOT_SAME_DEVICE as an HResult: the destination is on another volume.</summary>
    internal const int NotSameDevice = unchecked((int)0x80070011);

    /// <summary>True when two paths have different roots (drive letters or shares), compared ignoring case.</summary>
    internal static bool OnOtherVolume(string source, string destination) =>
        !string.Equals(Path.GetPathRoot(Path.GetFullPath(source)), Path.GetPathRoot(Path.GetFullPath(destination)),
            StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public ValueTask CreateFolderAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(path);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public async ValueTask CopyFileAsync(string source, string destination, bool overwrite, CancellationToken cancellationToken) =>
        await Task.Run(() => File.Copy(source, destination, overwrite), cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public async ValueTask MoveAsync(string source, string destination, CancellationToken cancellationToken) =>
        await Task.Run(
            () =>
            {
                if (Directory.Exists(source))
                {
                    // Directory.Move refuses another drive with an IOException of its own HResult (COR_E_IO) before it
                    // calls Windows, so the copy-and-delete fallback wouldn't know it (IFileOperations.MoveAsync).
                    if (OnOtherVolume(source, destination))
                    {
                        throw new IOException($"{destination} is on another volume than {source}.", NotSameDevice);
                    }

                    Directory.Move(source, destination);
                }
                else
                {
                    File.Move(source, destination);
                }
            },
            cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public ValueTask DeleteFileAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        File.Delete(path);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public async ValueTask DeleteFolderAsync(string path, bool recursive, CancellationToken cancellationToken) =>
        // Directory.Delete removes a junction or a symbolic link inside the tree without following it.
        await Task.Run(() => Directory.Delete(path, recursive), cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public ValueTask<Stream> OpenReadAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<Stream>(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));
    }

    /// <inheritdoc/>
    /// <remarks>The content goes to a temporary file beside <paramref name="path"/>, which is flushed to the disk and
    /// then replaces it (§10.2), so a failure part-way leaves the file as it was.</remarks>
    public async ValueTask WriteFileAsync(string path, Stream content, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(content);
        string full = Path.GetFullPath(path);
        string temp = Path.Combine(Path.GetDirectoryName(full) ?? ".",
            $".{Path.GetFileName(full)}.{Guid.NewGuid().ToString("N")[..8]}.xterminal-tmp");
        try
        {
            var target = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await using (target.ConfigureAwait(false))
            {
                await content.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
                await target.FlushAsync(cancellationToken).ConfigureAwait(false);
                target.Flush(flushToDisk: true);
            }

            if (File.Exists(full))
            {
                File.Replace(temp, full, destinationBackupFileName: null);
            }
            else
            {
                File.Move(temp, full);
            }
        }
        catch
        {
            TryDelete(temp);
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Best effort while the write's own failure is reported.
        }
    }
}
