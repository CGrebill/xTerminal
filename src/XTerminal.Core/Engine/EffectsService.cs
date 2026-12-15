using System.Globalization;
using XTerminal.Core.Language;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>What a block's effects are journaled under.</summary>
/// <param name="SessionName">The Console's name.</param>
/// <param name="BlockNumber">The block's number.</param>
/// <param name="Bound">The bound id form (§4.10).</param>
/// <param name="Unbound">The unbound id form, to show the command in the user's words.</param>
/// <param name="Text">The block's line in the user's words, or null.</param>
/// <param name="Module">The id of the module whose command it is, for custom steps.</param>
internal sealed record EffectsScope(string SessionName, int BlockNumber, CommandForm Bound, CommandForm Unbound, string? Text, string Module);

/// <summary>The effects service of one block (architecture §3.5, §3.6). In Run mode it does each change, then journals
/// its inverse; in Preview mode it checks what a run would check, writes a <see cref="PlannedChange"/> and changes
/// nothing. The journal entry is created with the first step.</summary>
internal sealed class EffectsService(RunMode mode, UndoJournal journal, EffectsScope scope, IResultWriter? writer = null,
    ProcessRunner? processes = null) : IEffects
{
    private readonly object _gate = new();
    private readonly FileServices _files = journal.Files;

    // Preview mode: what the plan created and removed so far, so later effects see them (a folder copy's files land in
    // the folder it creates).
    private readonly Dictionary<string, FileEntry> _created = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _gone = new(StringComparer.OrdinalIgnoreCase);
    private UndoJournal.Entry? _entry;
    private bool _sealed;
    private int _blobs;

    public RunMode Mode { get; } = mode;

    /// <summary>True only after the user confirmed a Destructive block: then the service may delete for good.</summary>
    public bool PermanentAllowed { get; init; }

    public ValueTask<ProcessExit> RunChangingAsync(ProcessSpec spec, IProcessObserver? observer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(spec);
        return processes is null
            ? throw new CommandException("Running programs isn't available in this build.", "core.processes-unavailable")
            : processes.RunChangingAsync(spec, observer, writer, cancellationToken);
    }

    public async ValueTask<FileEntry> CreateFolderAsync(string folder, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        if (await StatAsync(folder, cancellationToken).ConfigureAwait(false) is { } existing)
        {
            throw existing.IsFolder
                ? new CommandException($"The folder {folder} already exists.", "files.already-exists")
                : new CommandException($"{folder} is a file, not a folder.", "files.not-a-folder");
        }

        await RequireParentAsync(folder, cancellationToken).ConfigureAwait(false);
        if (Mode == RunMode.Preview)
        {
            var planned = new FileEntry(folder, WindowsPath.Name(folder), true, null, DateTimeOffset.Now, FileEntryAttributes.None);
            Plan(planned, new PlannedChange(PlannedChangeKind.Create, folder, "folder"));
            return planned;
        }

        try
        {
            await _files.Operations.CreateFolderAsync(folder, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (Explainable(e))
        {
            throw _files.Explainer.Explain(e, folder, FileVerb.Create);
        }

        FileEntry created = await _files.Queries.GetAsync(folder, CancellationToken.None).ConfigureAwait(false)
            ?? new FileEntry(folder, WindowsPath.Name(folder), true, null, DateTimeOffset.Now, FileEntryAttributes.None);
        await RecordAsync(FileStep.CreatedFolderStep(_files, folder), cancellationToken).ConfigureAwait(false);
        return created;
    }

    public async ValueTask<FileEntry> CopyFileAsync(string source, string destination, bool overwrite, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(source);
        ArgumentException.ThrowIfNullOrEmpty(destination);
        FileEntry file = await StatAsync(source, cancellationToken).ConfigureAwait(false)
            ?? throw new CommandException($"There is no file {source}.", "files.not-found");
        if (file.IsFolder)
        {
            throw new InvalidOperationException($"{source} is a folder: copy its files one by one.");
        }

        FileEntry? existing = await StatAsync(destination, cancellationToken).ConfigureAwait(false);
        if (existing is { IsFolder: true })
        {
            throw new CommandException($"{destination} is a folder.", "files.already-exists");
        }

        if (existing is not null && !overwrite)
        {
            throw new CommandException($"{destination} already exists.", "files.already-exists", "Add Overwrite to replace it.");
        }

        await RequireParentAsync(destination, cancellationToken).ConfigureAwait(false);
        bool saveable = existing is not null && FileServices.Hashable(existing);
        if (Mode == RunMode.Preview)
        {
            var planned = new FileEntry(destination, WindowsPath.Name(destination), false, file.Length, file.LastWriteTime, FileEntryAttributes.None);
            Plan(planned, existing is null
                ? new PlannedChange(PlannedChangeKind.Create, destination, "copy of " + source, file.Length)
                : new PlannedChange(PlannedChangeKind.Modify, destination,
                    saveable ? "replaces" : "replaces; can't be undone: " + Unsaveable(existing), existing.Length));
            return planned;
        }

        string? blob = null;
        long blobSize = 0;
        string? blobHash = null;
        if (saveable)
        {
            // The old content is saved and flushed before the overwrite (§3.6). The entry begins first, so the blob is
            // named after it, and the journal's file is held before anything is saved to the data folder.
            await EnsureEntryAsync().ConfigureAwait(false);
            blob = string.Create(CultureInfo.InvariantCulture, $"{_entry!.Id}-{Interlocked.Increment(ref _blobs)}.bin");
            blobSize = existing!.Length ?? 0;
            try
            {
                Stream old = await _files.Operations.OpenReadAsync(destination, cancellationToken).ConfigureAwait(false);
                await using (old.ConfigureAwait(false))
                {
                    await _files.Blobs.SaveAsync(blob, old, cancellationToken).ConfigureAwait(false);
                }

                blobHash = await _files.BlobHashAsync(blob, cancellationToken).ConfigureAwait(false)
                    ?? throw new IOException($"The content of {destination} couldn't be saved for undo.");
            }
            catch (Exception e)
            {
                // Nothing was overwritten yet: the half-saved content goes.
                TryDeleteBlob(blob);
                if (Explainable(e))
                {
                    throw _files.Explainer.Explain(e, destination, FileVerb.Read);
                }

                throw;
            }
        }

        Exception? failure = null;
        try
        {
            await _files.Operations.CopyFileAsync(source, destination, overwrite, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not (CommandException or InvalidOperationException))
        {
            failure = e;
        }

        if (blob is not null)
        {
            // From the moment the copy starts the file may have changed, so the step that names the saved content is
            // recorded on every way out, unless the file still holds exactly the saved content (§3.6).
            if (failure is not null && await HoldsAsync(destination, blobHash!).ConfigureAwait(false))
            {
                TryDeleteBlob(blob);
            }
            else
            {
                await RecordAsync(await FileStep.OverwrittenStepAsync(_files, destination, blob, blobSize, blobHash!, CancellationToken.None)
                    .ConfigureAwait(false), CancellationToken.None).ConfigureAwait(false);
            }
        }

        if (failure is not null)
        {
            if (!Explainable(failure))
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
            }

            // A missing source is the source's error; anything else (in use, access denied, a full disk) is most
            // likely the destination's, which is the file being written.
            throw _files.Explainer.Explain(failure, failure is FileNotFoundException or DirectoryNotFoundException ? source : destination,
                FileVerb.Copy);
        }

        FileEntry copy = await _files.Queries.GetAsync(destination, CancellationToken.None).ConfigureAwait(false)
            ?? new FileEntry(destination, WindowsPath.Name(destination), false, file.Length, file.LastWriteTime, FileEntryAttributes.None);
        if (existing is null)
        {
            await RecordAsync(await FileStep.CreatedFileStepAsync(_files, copy, CancellationToken.None).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        }

        return copy;
    }

    public async ValueTask<FileEntry> MoveAsync(string source, string destination, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(source);
        ArgumentException.ThrowIfNullOrEmpty(destination);
        FileEntry item = await StatAsync(source, cancellationToken).ConfigureAwait(false)
            ?? throw new CommandException($"There is no file or folder {source}.", "files.not-found");
        if (await StatAsync(destination, cancellationToken).ConfigureAwait(false) is not null
            && !string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
        {
            throw new CommandException($"{destination} already exists.", "files.already-exists");
        }

        await RequireParentAsync(destination, cancellationToken).ConfigureAwait(false);
        if (Mode == RunMode.Preview)
        {
            FileEntry planned = item with { FullPath = destination, Name = WindowsPath.Name(destination) };
            lock (_gate)
            {
                _gone.Add(source);
            }

            Plan(planned, new PlannedChange(PlannedChangeKind.Move, source, destination));
            return planned;
        }

        try
        {
            await _files.MoveAsync(source, destination, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (Explainable(e))
        {
            throw _files.Explainer.Explain(e, source, FileVerb.Move);
        }

        FileEntry moved = await _files.Queries.GetAsync(destination, CancellationToken.None).ConfigureAwait(false)
            ?? item with { FullPath = destination, Name = WindowsPath.Name(destination) };
        await RecordAsync(FileStep.MovedStep(_files, source, destination, moved), cancellationToken).ConfigureAwait(false);
        return moved;
    }

    public async ValueTask<DeleteOutcome> DeleteAsync(string target, DeleteMode mode, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(target);
        FileEntry item = await StatAsync(target, cancellationToken).ConfigureAwait(false)
            ?? throw new CommandException($"There is no file or folder {target}.", "files.not-found");
        if (mode == DeleteMode.Permanent)
        {
            if (Mode == RunMode.Preview)
            {
                long size = await _files.SizeAsync(item, cancellationToken).ConfigureAwait(false);
                Gone(target, new PlannedChange(PlannedChangeKind.Delete, target, "permanently", size));
                return DeleteOutcome.DeletedPermanently;
            }

            if (!PermanentAllowed)
            {
                throw new InvalidOperationException("A permanent delete needs the user's confirmation of a Destructive block.");
            }

            await DeletePermanentlyAsync(item, cancellationToken).ConfigureAwait(false);
            return DeleteOutcome.DeletedPermanently;
        }

        long bytes = await _files.SizeAsync(item, cancellationToken).ConfigureAwait(false);
        RecycleCheck check = await _files.RecycleBin.CanRecycleAsync(target, bytes, cancellationToken).ConfigureAwait(false);
        if (Mode == RunMode.Preview)
        {
            Gone(target, new PlannedChange(PlannedChangeKind.Delete, target,
                check.CanRecycle ? "to the Recycle Bin" : "permanently: " + check.Reason, bytes));
            return check.CanRecycle ? DeleteOutcome.Recycled : DeleteOutcome.DeletedPermanently;
        }

        if (!check.CanRecycle)
        {
            if (!PermanentAllowed)
            {
                // Never a silent permanent delete (§3.6): the classifier makes the block confirm first.
                throw new CommandException($"{target} can't go to the Recycle Bin, so it wasn't deleted: {check.Reason}.",
                    "files.no-recycle-bin", "To delete it for good, add Permanently.", [$"Delete {Value(target)} Permanently"]);
            }

            await DeletePermanentlyAsync(item, cancellationToken).ConfigureAwait(false);
            return DeleteOutcome.DeletedPermanently;
        }

        RecycleOutcome outcome;
        try
        {
            outcome = await _files.RecycleBin.RecycleAsync(target, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (Explainable(e))
        {
            throw _files.Explainer.Explain(e, target, FileVerb.Delete);
        }

        if (outcome is { Outcome: DeleteOutcome.Recycled, Record: { } record })
        {
            await RecordAsync(FileStep.RecycledStep(_files, target, record), cancellationToken).ConfigureAwait(false);
            return DeleteOutcome.Recycled;
        }

        // The bin didn't keep it (D-083 item 11): it is gone for good, and there is nothing to undo.
        return DeleteOutcome.DeletedPermanently;
    }

    public async ValueTask RecordUndoAsync(IUndoAction action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (Mode == RunMode.Preview)
        {
            return;
        }

        await RecordAsync(new ModuleStep(action, scope.Module), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Seals the entry, if one was created: completed and cancelled blocks alike (§3.6).</summary>
    public void Seal(BlockState state)
    {
        lock (_gate)
        {
            _sealed = true;
            if (_entry is not null)
            {
                journal.Seal(_entry, state);
            }
        }
    }

    private static bool Explainable(Exception e) => e is not (OperationCanceledException or CommandException or InvalidOperationException);

    /// <summary>True when a file still holds exactly the content with this hash; false when it doesn't or can't be read.</summary>
    private async Task<bool> HoldsAsync(string path, string hash)
    {
        try
        {
            return await _files.HashAsync(path, CancellationToken.None).ConfigureAwait(false) == hash;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void TryDeleteBlob(string blob)
    {
        try
        {
            _files.Blobs.Delete(blob);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // An orphan blob is deleted at the next start.
        }
    }

    private static string Unsaveable(FileEntry existing) =>
        existing.Attributes.HasFlag(FileEntryAttributes.CloudPlaceholder) ? "its content isn't on this PC" : "over the size limit";

    private static readonly System.Buffers.SearchValues<char> QuotedCharacters = System.Buffers.SearchValues.Create(" \t\"#*?=;&|<>");

    /// <summary>A path as a value in a suggested line, quoted when the language would read it otherwise.</summary>
    private static string Value(string path) =>
        path.AsSpan().IndexOfAny(QuotedCharacters) >= 0 ? "\"" + path.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : path;

    private async Task DeletePermanentlyAsync(FileEntry item, CancellationToken cancellationToken)
    {
        try
        {
            if (item.IsFolder && !item.Attributes.HasFlag(FileEntryAttributes.ReparsePoint))
            {
                await _files.Operations.DeleteFolderAsync(item.FullPath, recursive: true, cancellationToken).ConfigureAwait(false);
            }
            else if (item.IsFolder)
            {
                // A link to a folder: remove the link, never what it points to.
                await _files.Operations.DeleteFolderAsync(item.FullPath, recursive: false, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await _files.Operations.DeleteFileAsync(item.FullPath, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (Explainable(e))
        {
            throw _files.Explainer.Explain(e, item.FullPath, FileVerb.Delete);
        }
    }

    /// <summary>The entry at a path; in Preview mode, as the plan so far leaves it.</summary>
    private async Task<FileEntry?> StatAsync(string path, CancellationToken cancellationToken)
    {
        if (Mode == RunMode.Preview)
        {
            lock (_gate)
            {
                if (_created.TryGetValue(path, out FileEntry? planned))
                {
                    return planned;
                }

                for (string? at = path; at is not null; at = WindowsPath.Parent(at))
                {
                    if (_gone.Contains(at))
                    {
                        return null;
                    }
                }
            }
        }

        return await _files.Queries.GetAsync(path, cancellationToken).ConfigureAwait(false);
    }

    private async Task RequireParentAsync(string path, CancellationToken cancellationToken)
    {
        if (WindowsPath.Parent(path) is { } parent && await StatAsync(parent, cancellationToken).ConfigureAwait(false) is not { IsFolder: true })
        {
            throw new CommandException($"There is no folder {parent}.", "files.not-found");
        }
    }

    private void Plan(FileEntry planned, PlannedChange change)
    {
        lock (_gate)
        {
            _created[planned.FullPath] = planned;
            _gone.Remove(planned.FullPath);
        }

        writer?.Write(change);
    }

    private void Gone(string path, PlannedChange change)
    {
        lock (_gate)
        {
            _gone.Add(path);
            _created.Remove(path);
        }

        writer?.Write(change);
    }

    private async Task RecordAsync(IUndoAction action, CancellationToken cancellationToken)
    {
        UndoStep step = action switch
        {
            IPersistentStep persistent => new UndoStep(persistent.Type, action.Description, action),
            _ => new UndoStep("custom", action.Description, action),
        };
        // Never cancelled here: the effect is done, so its step must be kept (§3.6).
        _ = cancellationToken;
        UndoJournal.Entry entry = await EnsureEntryAsync().ConfigureAwait(false);
        journal.Record(entry, step);
    }

    private async Task<UndoJournal.Entry> EnsureEntryAsync()
    {
        await journal.Ready.ConfigureAwait(false);
        lock (_gate)
        {
            if (_sealed)
            {
                // A step recorded after the block ended (work the command didn't await) has no entry to join.
                throw new InvalidOperationException("The block has finished; its undo entry is sealed.");
            }

            return _entry ??= journal.Begin(scope.SessionName, scope.BlockNumber, scope.Bound, scope.Unbound, scope.Text);
        }
    }
}
