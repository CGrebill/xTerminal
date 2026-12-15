using System.Globalization;
using System.Security.Cryptography;
using XTerminal.Core.Data;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>Where the content of overwritten files is kept until undo (architecture §3.6): <c>undo\blobs\</c> in the
/// data folder, or memory when there is none.</summary>
internal abstract class BlobStore
{
    /// <summary>Saves content under a name and flushes it to the disk before the overwrite happens.</summary>
    public abstract Task SaveAsync(string name, Stream content, CancellationToken cancellationToken);

    /// <summary>Opens saved content, or null when it is gone.</summary>
    public abstract Stream? Open(string name);

    /// <summary>Deletes saved content; nothing happens when it is gone.</summary>
    public abstract void Delete(string name);

    /// <summary>The names of every saved blob.</summary>
    public abstract IReadOnlyList<string> Names();

    /// <summary>True when saved content goes to the data folder now.</summary>
    public abstract bool OnDisk { get; }

    public static BlobStore For(DataFolder? folder) => folder is null ? new MemoryBlobStore() : new DiskBlobStore(folder.UndoBlobs);

    /// <summary>A store that saves to <paramref name="disk"/> only while <paramref name="owned"/> says the journal file is
    /// held, and to memory otherwise, so a second xTerminal never overwrites or deletes the first one's blobs. Saved
    /// content is read from memory first, then from the disk.</summary>
    public static BlobStore Guarded(BlobStore disk, Func<bool> owned) => new GuardedBlobStore(disk, owned);

    private sealed class MemoryBlobStore : BlobStore
    {
        private readonly Dictionary<string, byte[]> _blobs = new(StringComparer.Ordinal);

        public override async Task SaveAsync(string name, Stream content, CancellationToken cancellationToken)
        {
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            lock (_blobs)
            {
                _blobs[name] = buffer.ToArray();
            }
        }

        public override Stream? Open(string name)
        {
            lock (_blobs)
            {
                return _blobs.TryGetValue(name, out byte[]? bytes) ? new MemoryStream(bytes, writable: false) : null;
            }
        }

        public override void Delete(string name)
        {
            lock (_blobs)
            {
                _blobs.Remove(name);
            }
        }

        public override IReadOnlyList<string> Names()
        {
            lock (_blobs)
            {
                return [.. _blobs.Keys];
            }
        }

        public override bool OnDisk => false;
    }

    private sealed class GuardedBlobStore(BlobStore disk, Func<bool> owned) : BlobStore
    {
        private readonly MemoryBlobStore _memory = new();

        public override bool OnDisk => disk.OnDisk && owned();

        public override Task SaveAsync(string name, Stream content, CancellationToken cancellationToken) =>
            OnDisk ? disk.SaveAsync(name, content, cancellationToken) : _memory.SaveAsync(name, content, cancellationToken);

        public override Stream? Open(string name) => _memory.Open(name) ?? disk.Open(name);

        public override void Delete(string name)
        {
            if (OnDisk)
            {
                disk.Delete(name);
            }
            else
            {
                _memory.Delete(name);
            }
        }

        public override IReadOnlyList<string> Names() => OnDisk ? disk.Names() : _memory.Names();
    }

    private sealed class DiskBlobStore(string folder) : BlobStore
    {
        public override async Task SaveAsync(string name, Stream content, CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(folder);
            var target = new FileStream(Path.Combine(folder, name), FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await using (target.ConfigureAwait(false))
            {
                await content.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
                await target.FlushAsync(cancellationToken).ConfigureAwait(false);
                target.Flush(flushToDisk: true);
            }
        }

        public override Stream? Open(string name)
        {
            string path = Path.Combine(folder, name);
            return File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
        }

        public override void Delete(string name)
        {
            string path = Path.Combine(folder, name);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        public override IReadOnlyList<string> Names() =>
            Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder, "*.bin").Select(Path.GetFileName).OfType<string>()] : [];

        public override bool OnDisk => true;
    }
}

/// <summary>What file effects and their undo steps share: the file system, the Recycle Bin and the blob store.</summary>
internal sealed record FileServices(IFileQueries Queries, IFileOperations Operations, IRecycleBin RecycleBin,
    IFileErrorExplainer Explainer, BlobStore Blobs)
{
    /// <summary>Files up to this size are hashed and have their old content saved before an overwrite (§3.6).</summary>
    public const long ContentCap = 64L * 1024 * 1024;

    /// <summary>The size of a file, or a folder's files summed. Links inside a folder aren't followed. It is an
    /// estimate: a folder that can't be listed counts what was listed before the error, so the delete itself reports
    /// what it can't reach (and the Recycle Bin's capacity rule may see less than the real size).</summary>
    public async Task<long> SizeAsync(FileEntry entry, CancellationToken cancellationToken)
    {
        if (!entry.IsFolder)
        {
            return entry.Length ?? 0;
        }

        long total = 0;
        try
        {
            await foreach (FileEntry child in Queries.ListAsync(entry.FullPath, new FileListOptions(IncludeHidden: true), cancellationToken).ConfigureAwait(false))
            {
                if (!child.Attributes.HasFlag(FileEntryAttributes.ReparsePoint))
                {
                    total += await SizeAsync(child, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            // An unreadable folder: counted as far as it was listed.
        }

        return total;
    }

    /// <summary>The SHA-256 of a file's content, as lowercase hex.</summary>
    public async Task<string> HashAsync(string path, CancellationToken cancellationToken)
    {
        Stream stream = await Operations.OpenReadAsync(path, cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        }
    }

    /// <summary>The SHA-256 of saved content, as lowercase hex, or null when it is gone.</summary>
    public async Task<string?> BlobHashAsync(string name, CancellationToken cancellationToken)
    {
        Stream? stream = Blobs.Open(name);
        if (stream is null)
        {
            return null;
        }

        await using (stream.ConfigureAwait(false))
        {
            return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        }
    }

    /// <summary>True when the file can be hashed: not too big and its content is on the disk.</summary>
    public static bool Hashable(FileEntry entry) =>
        !entry.IsFolder && (entry.Length ?? 0) <= ContentCap && !entry.Attributes.HasFlag(FileEntryAttributes.CloudPlaceholder);

    /// <summary>Moves a file or folder; across volumes it copies, then deletes the source once every copy succeeded.</summary>
    public async Task MoveAsync(string source, string destination, CancellationToken cancellationToken)
    {
        try
        {
            await Operations.MoveAsync(source, destination, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException e) when (e.HResult == PhysicalFileOperations.NotSameDevice)
        {
            FileEntry entry = await Queries.GetAsync(source, cancellationToken).ConfigureAwait(false)
                ?? throw new FileNotFoundException($"There is no file or folder {source}.", source);

            // A copy can't carry links (§7.8), and the delete that follows would lose them: refuse before anything changes.
            if (entry.IsFolder && await HoldsLinkAsync(entry, cancellationToken).ConfigureAwait(false))
            {
                throw new CommandException($"{source} holds links, which a move to another drive can't carry, so it wasn't moved.",
                    code: null, "Copy it, then Delete it: the copy skips the links.");
            }

            try
            {
                await CopyTreeAsync(entry, destination, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // Leave no half copy behind: the source is still whole.
                await RemoveAsync(destination, CancellationToken.None).ConfigureAwait(false);
                throw;
            }

            if (entry.IsFolder)
            {
                try
                {
                    await Operations.DeleteFolderAsync(source, recursive: true, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
                {
                    // Part of the source may be gone already, so the copy is kept: it is the only whole one.
                    CommandException explained = Explainer.Explain(failure, source, FileVerb.Delete);
                    throw new CommandException(
                        $"{source} was copied to {destination}, but not all of it could be removed, so both are there now: {explained.Message}",
                        explained.Code, explained.Hint);
                }
            }
            else
            {
                try
                {
                    await Operations.DeleteFileAsync(source, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
                {
                    // The source file is still whole, so the copy goes and the move fails as a whole.
                    await RemoveAsync(destination, CancellationToken.None).ConfigureAwait(false);
                    throw;
                }
            }
        }
    }

    /// <summary>True when a folder is a link or holds one anywhere inside.</summary>
    private async Task<bool> HoldsLinkAsync(FileEntry folder, CancellationToken cancellationToken)
    {
        if (folder.Attributes.HasFlag(FileEntryAttributes.ReparsePoint))
        {
            return true;
        }

        await foreach (FileEntry child in Queries.ListAsync(folder.FullPath, new FileListOptions(IncludeHidden: true), cancellationToken).ConfigureAwait(false))
        {
            if (child.Attributes.HasFlag(FileEntryAttributes.ReparsePoint)
                || (child.IsFolder && await HoldsLinkAsync(child, cancellationToken).ConfigureAwait(false)))
            {
                return true;
            }
        }

        return false;
    }

    private async Task CopyTreeAsync(FileEntry entry, string destination, CancellationToken cancellationToken)
    {
        if (!entry.IsFolder)
        {
            await Operations.CopyFileAsync(entry.FullPath, destination, overwrite: false, cancellationToken).ConfigureAwait(false);
            return;
        }

        await Operations.CreateFolderAsync(destination, cancellationToken).ConfigureAwait(false);
        await foreach (FileEntry child in Queries.ListAsync(entry.FullPath, new FileListOptions(IncludeHidden: true), cancellationToken).ConfigureAwait(false))
        {
            if (!child.Attributes.HasFlag(FileEntryAttributes.ReparsePoint))
            {
                await CopyTreeAsync(child, WindowsPath.Full(destination, child.Name), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task RemoveAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            switch (await Queries.GetAsync(path, cancellationToken).ConfigureAwait(false))
            {
                case { IsFolder: true }:
                    await Operations.DeleteFolderAsync(path, recursive: true, cancellationToken).ConfigureAwait(false);
                    break;
                case { IsFolder: false }:
                    await Operations.DeleteFileAsync(path, cancellationToken).ConfigureAwait(false);
                    break;
            }
        }
#pragma warning disable CA1031 // Best effort while another failure is being reported.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }
}

/// <summary>An undo step whose type the journal can write and read back after a restart (architecture §5.4).</summary>
internal interface IPersistentStep : IUndoAction
{
    /// <summary>The step type, e.g. <c>files.created-file</c>.</summary>
    string Type { get; }

    /// <summary>The data that recreates it.</summary>
    IReadOnlyDictionary<string, string> Data { get; }
}

/// <summary>An undo step that can describe what undoing it changes, for the Undo preview.</summary>
internal interface IDescribedStep : IUndoAction
{
    /// <summary>What undoing it changes.</summary>
    PlannedChange Change { get; }
}

/// <summary>The journaled inverses of the file effects (build plan 5.3 table). Each checks its preconditions before
/// it runs, so a step whose files changed since is skipped with the reason (§3.6).</summary>
internal sealed class FileStep(FileServices services, string type, IReadOnlyDictionary<string, string> data) : IPersistentStep, IDescribedStep
{
    public const string CreatedFolder = "files.created-folder";
    public const string CreatedFile = "files.created-file";
    public const string Overwritten = "files.overwritten";
    public const string Moved = "files.moved";
    public const string Recycled = "files.recycled";

    public static readonly IReadOnlySet<string> Types = new HashSet<string>(StringComparer.Ordinal) { CreatedFolder, CreatedFile, Overwritten, Moved, Recycled };

    public string Type { get; } = type;

    public IReadOnlyDictionary<string, string> Data { get; } = data;

    public string Description => Type switch
    {
        CreatedFolder => $"Remove the folder {Get("path")}",
        CreatedFile => $"Delete the copy {Get("path")}",
        Overwritten => $"Put back the replaced content of {Get("path")}",
        Moved => $"Move {Get("to")} back to {Get("from")}",
        Recycled => $"Restore {Get("originalPath")} from the Recycle Bin",
        _ => Type,
    };

    public PlannedChange Change => Type switch
    {
        CreatedFolder => new(PlannedChangeKind.Delete, Get("path"), "remove the empty folder"),
        CreatedFile => new(PlannedChangeKind.Delete, Get("path"), "to the Recycle Bin", Long("size")),
        Overwritten => new(PlannedChangeKind.Modify, Get("path"), "put back the replaced content", Long("blobSize")),
        Moved => new(PlannedChangeKind.Move, Get("to"), Get("from")),
        Recycled => new(PlannedChangeKind.Create, Get("originalPath"), "restore from the Recycle Bin"),
        _ => new(PlannedChangeKind.Modify, Description),
    };

    public static FileStep CreatedFolderStep(FileServices services, string path) =>
        new(services, CreatedFolder, new Dictionary<string, string> { ["path"] = path });

    public static FileStep RecycledStep(FileServices services, string originalPath, string record) =>
        new(services, Recycled, new Dictionary<string, string> { ["originalPath"] = originalPath, ["record"] = record });

    public static FileStep MovedStep(FileServices services, string from, string to, FileEntry moved) =>
        new(services, Moved, new Dictionary<string, string>
        {
            ["from"] = from,
            ["to"] = to,
            ["folder"] = moved.IsFolder ? "true" : "false",
            ["size"] = (moved.Length ?? 0).ToString(CultureInfo.InvariantCulture),
            ["time"] = moved.LastWriteTime.UtcTicks.ToString(CultureInfo.InvariantCulture),
        });

    /// <summary>The step of a new file: its hash when it can be hashed, else its size and time (§3.6, §7.8).</summary>
    public static async Task<FileStep> CreatedFileStepAsync(FileServices services, FileEntry copy, CancellationToken cancellationToken)
    {
        var data = new Dictionary<string, string>
        {
            ["path"] = copy.FullPath,
            ["size"] = (copy.Length ?? 0).ToString(CultureInfo.InvariantCulture),
            ["time"] = copy.LastWriteTime.UtcTicks.ToString(CultureInfo.InvariantCulture),
        };
        if (FileServices.Hashable(copy))
        {
            data["sha256"] = await services.HashAsync(copy.FullPath, cancellationToken).ConfigureAwait(false);
        }

        return new(services, CreatedFile, data);
    }

    /// <summary>The step of an overwritten file: the saved content with its hash, and the file as the copy left it (its
    /// hash when it can be read and hashed, and always its size and time). It never fails, because the file has
    /// changed already and the step is the only way back to the saved content (§3.6).</summary>
    public static async Task<FileStep> OverwrittenStepAsync(FileServices services, string path, string blob, long blobSize, string blobHash,
        CancellationToken cancellationToken)
    {
        var data = new Dictionary<string, string>
        {
            ["path"] = path,
            ["blob"] = blob,
            ["blobSize"] = blobSize.ToString(CultureInfo.InvariantCulture),
            ["blobSha256"] = blobHash,
        };
        try
        {
            FileEntry? current = await services.Queries.GetAsync(path, cancellationToken).ConfigureAwait(false);
            if (current is null)
            {
                // A copy that failed after the old file went: undo writes the saved content back while nothing is there.
                data["absent"] = "true";
            }
            else if (current is { IsFolder: false } file)
            {
                data["size"] = (file.Length ?? 0).ToString(CultureInfo.InvariantCulture);
                data["time"] = file.LastWriteTime.UtcTicks.ToString(CultureInfo.InvariantCulture);
                if (FileServices.Hashable(file))
                {
                    data["sha256"] = await services.HashAsync(path, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The size and time, or nothing: the step's check then says the file changed, and the content is kept.
        }

        return new(services, Overwritten, data);
    }

    public async ValueTask<UndoCheck> CanUndoAsync(CancellationToken cancellationToken)
    {
        IFileQueries queries = services.Queries;
        switch (Type)
        {
            case CreatedFolder:
                {
                    string path = Get("path");
                    if (await queries.GetAsync(path, cancellationToken).ConfigureAwait(false) is not { IsFolder: true })
                    {
                        return new(false, $"{path} is gone");
                    }

                    await foreach (FileEntry _ in queries.ListAsync(path, new FileListOptions(IncludeHidden: true), cancellationToken).ConfigureAwait(false))
                    {
                        return new(false, $"{path} isn't empty any more");
                    }

                    return new(true);
                }

            case CreatedFile:
                {
                    string path = Get("path");
                    if (await queries.GetAsync(path, cancellationToken).ConfigureAwait(false) is not { IsFolder: false } file)
                    {
                        return new(false, $"{path} is gone");
                    }

                    if (!await UnchangedAsync(file, cancellationToken).ConfigureAwait(false))
                    {
                        return new(false, $"{path} changed after it was copied");
                    }

                    RecycleCheck recycle = await services.RecycleBin.CanRecycleAsync(path, file.Length ?? 0, cancellationToken).ConfigureAwait(false);
                    return recycle.CanRecycle ? new(true) : new(false, $"the copy can't go to the Recycle Bin: {recycle.Reason}");
                }

            case Overwritten:
                {
                    string path = Get("path");
                    FileEntry? current = await queries.GetAsync(path, cancellationToken).ConfigureAwait(false);
                    bool absent = Data.ContainsKey("absent");
                    if (current is { IsFolder: true } || (current is null && !absent))
                    {
                        return new(false, $"{path} is gone");
                    }

                    // The saved content must be the one this step saved: never another xTerminal's under the same name.
                    string? saved = await services.BlobHashAsync(Get("blob"), cancellationToken).ConfigureAwait(false);
                    if (saved is null || (Data.TryGetValue("blobSha256", out string? expected) && saved != expected))
                    {
                        return new(false, "the replaced content wasn't kept");
                    }

                    // The file must be as the copy left it: still missing, or unchanged since.
                    return current is null
                        || (!absent && Data.ContainsKey("size") && await UnchangedAsync(current, cancellationToken).ConfigureAwait(false))
                        ? new(true)
                        : new(false, $"{path} changed after it was replaced");
                }

            case Moved:
                {
                    string from = Get("from");
                    string to = Get("to");
                    FileEntry? moved = await queries.GetAsync(to, cancellationToken).ConfigureAwait(false);
                    if (moved is null || moved.IsFolder != (Get("folder") == "true"))
                    {
                        return new(false, $"{to} is gone");
                    }

                    if (!moved.IsFolder && ((moved.Length ?? 0) != Long("size") || moved.LastWriteTime.UtcTicks != Long("time")))
                    {
                        return new(false, $"{to} changed after it was moved");
                    }

                    if (await queries.GetAsync(from, cancellationToken).ConfigureAwait(false) is not null && !SameButCase(from, to))
                    {
                        return new(false, $"{from} is taken");
                    }

                    return queries.ParentOf(from) is { } parent && await queries.GetAsync(parent, cancellationToken).ConfigureAwait(false) is not { IsFolder: true }
                        ? new(false, $"{parent} is gone")
                        : new(true);
                }

            case Recycled:
                return await services.RecycleBin.CanRestoreAsync(Get("record"), Get("originalPath"), cancellationToken).ConfigureAwait(false);

            default:
                return new(false, $"xTerminal doesn't know how to undo a {Type} step");
        }
    }

    public async ValueTask UndoAsync(CancellationToken cancellationToken)
    {
        switch (Type)
        {
            case CreatedFolder:
                await services.Operations.DeleteFolderAsync(Get("path"), recursive: false, cancellationToken).ConfigureAwait(false);
                break;
            case CreatedFile:
                {
                    // A permanent delete is never hidden in an undo: CanUndoAsync checked that the copy can be recycled,
                    // and a bin that didn't keep it after all is reported (D-083 item 11).
                    RecycleOutcome outcome = await services.RecycleBin.RecycleAsync(Get("path"), cancellationToken).ConfigureAwait(false);
                    if (outcome.Outcome == DeleteOutcome.DeletedPermanently)
                    {
                        throw new CommandException($"The copy {Get("path")} was deleted permanently: the Recycle Bin didn't keep it.",
                            "files.no-recycle-bin");
                    }

                    break;
                }
            case Overwritten:
                {
                    Stream blob = services.Blobs.Open(Get("blob")) ?? throw new InvalidOperationException("The replaced content wasn't kept.");
                    await using (blob.ConfigureAwait(false))
                    {
                        await services.Operations.WriteFileAsync(Get("path"), blob, cancellationToken).ConfigureAwait(false);
                    }

                    break;
                }

            case Moved:
                await services.MoveAsync(Get("to"), Get("from"), cancellationToken).ConfigureAwait(false);
                break;
            case Recycled:
                await services.RecycleBin.RestoreAsync(Get("record"), Get("originalPath"), cancellationToken).ConfigureAwait(false);
                break;
            default:
                throw new InvalidOperationException($"xTerminal doesn't know how to undo a {Type} step.");
        }
    }

    private async Task<bool> UnchangedAsync(FileEntry file, CancellationToken cancellationToken) =>
        Data.TryGetValue("sha256", out string? hash) && FileServices.Hashable(file)
            ? await services.HashAsync(file.FullPath, cancellationToken).ConfigureAwait(false) == hash
            : (file.Length ?? 0) == Long("size") && file.LastWriteTime.UtcTicks == Long("time");

    private static bool SameButCase(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private string Get(string key) => Data.TryGetValue(key, out string? value) ? value : string.Empty;

    private long Long(string key) => long.TryParse(Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out long value) ? value : 0;
}

/// <summary>A step a module recorded with <see cref="IEffects.RecordUndoAsync"/>, read back after a restart: it can't
/// be undone, and says why (build plan 5.3 "Step types").</summary>
internal sealed class UnavailableStep(string description, string reason) : IDescribedStep
{
    public string Description { get; } = description;

    public PlannedChange Change => new(PlannedChangeKind.Modify, Description);

    public ValueTask<UndoCheck> CanUndoAsync(CancellationToken cancellationToken) => ValueTask.FromResult(new UndoCheck(false, reason));

    public ValueTask UndoAsync(CancellationToken cancellationToken) => throw new InvalidOperationException(reason);
}
