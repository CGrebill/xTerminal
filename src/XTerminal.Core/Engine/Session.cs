using System.Threading.Channels;
using XTerminal.Core.Language;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>The state behind a Console (architecture §1.2, §5.1): its name, Here, back stack and blocks.</summary>
public interface ISession
{
    /// <summary>The Console's name.</summary>
    string Name { get; }

    /// <summary>Here now, an absolute Windows path. Lines bind to the Here of the moment they are entered (§5.3).</summary>
    string Here { get; }

    /// <summary>Earlier Heres, oldest first; <c>Navigate Back</c> pops the last one.</summary>
    IReadOnlyList<string> BackStack { get; }

    /// <summary>The blocks, oldest first.</summary>
    IReadOnlyList<IBlock> Blocks { get; }

    /// <summary>Raised when Here changes.</summary>
    event EventHandler? HereChanged;

    /// <summary>Raised when the Here cache learned something: read the line again (§4.2 "fills in as checks complete").</summary>
    event EventHandler? CachesChanged;

    /// <summary>Raised when a block is added, while it is still Pending.</summary>
    event EventHandler<IBlock>? BlockAdded;

    /// <summary>Completes when the first listing of Here is cached, and the programs on PATH are listed.</summary>
    Task Ready { get; }

    /// <summary>The block Ctrl+C from the Console input would stop (AQ-77): the newest block the user started from this
    /// Console's input (not an action or a Stop block) that can still be stopped; null when there is none.</summary>
    IBlock? InputStopTarget { get; }

    /// <summary>Presses Stop on every block that can be stopped (<c>Stop All</c>, closing the window) and waits until they
    /// have ended and their lingering processes are gone.</summary>
    /// <param name="cancellationToken">Stops waiting; the presses stay.</param>
    Task StopAllAsync(CancellationToken cancellationToken = default);

    /// <summary>A snapshot to interpret a line against: the registry, the Vocabulary, Here and its caches, and the
    /// environment.</summary>
    ParseContext CreateParseContext();

    /// <summary>Binds a candidate against Here as it is now (Here is frozen into the command) and starts it.</summary>
    /// <param name="candidate">A runnable candidate from <see cref="ICommandLanguage.Interpret"/>.</param>
    /// <param name="typedText">The line as typed.</param>
    /// <param name="invoker">Who started it.</param>
    /// <returns>The new block.</returns>
    /// <exception cref="BindException">The candidate doesn't bind; no block is created (§5.6).</exception>
    IBlock Start(Candidate candidate, string typedText, Invoker invoker);

    /// <summary>Runs an item's action (architecture §3.10): the form is written as a line in the user's words and
    /// interpreted. When Enter runs it as the same command, it starts as an <see cref="Invoker.Action"/> block whose input
    /// is that line; otherwise nothing starts and the UI puts the line in the input.</summary>
    /// <param name="form">The unbound form, e.g. from <see cref="ItemActions.DefaultFor"/>.</param>
    ActionStart StartAction(CommandForm form);
}

/// <summary>A candidate didn't bind, so no block was created (§5.6).</summary>
public sealed class BindException : Exception
{
    /// <summary>Creates the exception.</summary>
    public BindException()
        : this("The line didn't bind.")
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    public BindException(string message)
        : base(message)
    {
        Diagnostics = [];
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public BindException(string message, Exception innerException)
        : base(message, innerException)
    {
        Diagnostics = [];
    }

    /// <summary>Creates the exception with the binding's diagnostics.</summary>
    /// <param name="diagnostics">Why the candidate didn't bind.</param>
    public BindException(IReadOnlyList<LanguageDiagnostic> diagnostics)
        : base(string.Join(" ", (diagnostics ?? []).Select(d => d.Message)))
    {
        Diagnostics = diagnostics ?? [];
    }

    /// <summary>Why the candidate didn't bind.</summary>
    public IReadOnlyList<LanguageDiagnostic> Diagnostics { get; }
}

internal sealed class Session : ISession, IBlockCache
{
    private readonly CommandHost _host;
    private readonly HereCache _cache;
    private readonly object _gate = new();
    private readonly List<string> _backStack = [];
    private readonly List<Block> _blocks = [];
    private readonly Channel<Func<Task>> _queue = Channel.CreateUnbounded<Func<Task>>(new UnboundedChannelOptions { SingleReader = true });
    private string _here;
    private int _lastNumber;

    public Session(CommandHost host, string name, string here)
    {
        _host = host;
        Name = name;
        _here = here;
        _cache = new HereCache(host.Files, () => CachesChanged?.Invoke(this, EventArgs.Empty));
        host.Processes.Programs.Changed += (_, _) => CachesChanged?.Invoke(this, EventArgs.Empty);
        Ready = Task.WhenAll(_cache.WarmAsync(here), host.Processes.Programs.Ready);
        _ = Task.Run(DrainAsync);
    }

    public event EventHandler? HereChanged;

    public event EventHandler? CachesChanged;

    public event EventHandler<IBlock>? BlockAdded;

    public string Name { get; }

    public string Here
    {
        get
        {
            lock (_gate)
            {
                return _here;
            }
        }
    }

    public IReadOnlyList<string> BackStack
    {
        get
        {
            lock (_gate)
            {
                return [.. _backStack];
            }
        }
    }

    public IReadOnlyList<IBlock> Blocks
    {
        get
        {
            lock (_gate)
            {
                return [.. _blocks];
            }
        }
    }

    public Task Ready { get; }

    public BlockInfo? Last
    {
        get
        {
            lock (_gate)
            {
                return _blocks.LastOrDefault(b => b.State.IsCompleted() && b.ResultCount > 0) is { } block ? Info(block) : null;
            }
        }
    }

    public BlockInfo? Find(int id)
    {
        lock (_gate)
        {
            return _blocks.FirstOrDefault(b => b.Number == id) is { } block ? Info(block) : null;
        }
    }

    public IBlock? InputStopTarget
    {
        get
        {
            Block[] blocks;
            lock (_gate)
            {
                blocks = [.. _blocks];
            }

            return blocks.LastOrDefault(b => b.Invoker == Invoker.User && !IsStop(b) && b.NextStopAction != StopAction.None);
        }
    }

    public async Task StopAllAsync(CancellationToken cancellationToken = default)
    {
        Block[] blocks;
        lock (_gate)
        {
            blocks = [.. _blocks];
        }

        Block[] stopping = [.. blocks.Where(b => !IsStop(b) && b.NextStopAction != StopAction.None)];
        await Task.WhenAll(stopping.Select(b => PressAsync(b, cancellationToken))).ConfigureAwait(false);
    }

    /// <summary>The id of <c>Stop</c>: a Stop block is never a target of Stop or Ctrl+C.</summary>
    internal const string StopCommandId = "console.stop";

    internal static bool IsStop(IBlock block) => string.Equals(block.Command.Descriptor.Id, StopCommandId, StringComparison.Ordinal);

    /// <summary>The Console's blocks as <c>Stop</c> sees them from block <paramref name="caller"/>.</summary>
    internal IBlockControl ControlFor(int caller) => new BlockControl(this, caller);

    /// <summary>One press of Stop, then the wait: until the block has ended, or its lingering processes are gone.</summary>
    private static async Task<StopResult> PressAsync(Block block, CancellationToken cancellationToken)
    {
        StopAction action = block.NextStopAction;
        if (action == StopAction.None)
        {
            return new StopResult(block.Number, block.CanonicalText, action, Describe(block));
        }

        block.Stop();
        if (action == StopAction.EndLingering)
        {
            return new StopResult(block.Number, block.CanonicalText, action, "Ended the processes it left running");
        }

        await block.Completion.WaitAsync(cancellationToken).ConfigureAwait(false);
        string summary = action switch
        {
            StopAction.Deny => "Answered No",
            StopAction.Cancel => "Cancelled before it started",
            _ => Describe(block),
        };
        return new StopResult(block.Number, block.CanonicalText, action, summary);
    }

    private static string Describe(Block block) => block.State switch
    {
        BlockState.Cancelled => block.Summary is { Length: > 0 } summary ? summary : "Stopped",
        BlockState.Denied => "Answered No",
        _ => block.Summary is { Length: > 0 } other ? other : block.State.ToString(),
    };

    public ParseContext CreateParseContext() => CreateParseContext(withUndo: true);

    private ParseContext CreateParseContext(bool withUndo)
    {
        string here = Here;
        var snapshot = new HereSnapshot(here, _host.Home, _cache.For(here), EmptyCaches.Instance, _host.Processes.Programs, EmptyCaches.Instance, this)
        {
            Undo = withUndo ? new UndoCache(this) : EmptyUndoCache.Instance,
            KnownFolders = _host.KnownFolders,
        };
        return new ParseContext(_host.Registry, _host.Vocabulary, snapshot) { Environment = _host.Environment };
    }

    public IBlock Start(Candidate candidate, string typedText, Invoker invoker)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(typedText);
        ParseContext context = CreateParseContext();
        BindResult result = _host.Language.Bind(candidate, context);
        if (!result.Succeeded)
        {
            throw new BindException(result.Diagnostics);
        }

        string canonical = _host.Language.ToCanonicalText(result.Command.Unbound, context).Text ?? candidate.Text;
        RunMode mode = result.Command.Preview ? RunMode.Preview : RunMode.Run;
        return _host.CommandRunner.Start(result.Command, this, invoker, mode, new BlockLine(typedText, candidate.Arrow, canonical));
    }

    public ActionStart StartAction(CommandForm form)
    {
        ArgumentNullException.ThrowIfNull(form);
        ParseContext context = CreateParseContext();
        if (_host.Language.ToCanonicalText(form, context).Text is not { } text)
        {
            return new ActionStart(null, string.Empty);
        }

        Interpretation interpretation = _host.Language.Interpret(text, context);
        if (interpretation.Enter != EnterAction.Run || interpretation.Top is not { } top || !string.Equals(top.Form.Id, form.Id, StringComparison.Ordinal))
        {
            return new ActionStart(null, text);
        }

        try
        {
            return new ActionStart(Start(top, text, Invoker.Action), text);
        }
        catch (BindException)
        {
            return new ActionStart(null, text);
        }
    }

    /// <summary>An id form in the user's words, or null when no text parses back to it (§4.10).</summary>
    internal string? Render(CommandForm form) => _host.Language.ToCanonicalText(form, CreateParseContext(withUndo: false)).Text;

    /// <summary>The line of a command started without one: its unbound form in the user's words.</summary>
    internal BlockLine Describe(BoundCommand command)
    {
        string text = _host.Language.ToCanonicalText(command.Unbound, CreateParseContext()).Text ?? command.Descriptor.Word;
        return new BlockLine(text, null, text);
    }

    internal Block AddBlock(BlockLine text, BoundCommand command, Invoker invoker, RunMode mode = RunMode.Run)
    {
        Block block;
        lock (_gate)
        {
            int number = ++_lastNumber;
            var live = new LiveText(_host.Processes.Settings,
                () => _host.Processes.CachePath(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Name}-{number}.txt")));
            block = new Block(number, text, command, invoker, mode, live);
            _blocks.Add(block);
        }

        BlockAdded?.Invoke(this, block);
        return block;
    }

    /// <summary>Queues work on the session's serial queue: one at a time, in submission order (§5.3).</summary>
    internal void Enqueue(Func<Task> work)
    {
        if (!_queue.Writer.TryWrite(work))
        {
            throw new InvalidOperationException("The session's queue is closed.");
        }
    }

    internal void MoveTo(string folder)
    {
        bool changed;
        lock (_gate)
        {
            changed = !string.Equals(_here, folder, StringComparison.OrdinalIgnoreCase);
            if (changed)
            {
                _backStack.Add(_here);
            }

            _here = folder;
        }

        if (changed)
        {
            OnHereChanged(folder);
        }
    }

    internal string? Back()
    {
        string folder;
        lock (_gate)
        {
            if (_backStack.Count == 0)
            {
                return null;
            }

            folder = _backStack[^1];
            _backStack.RemoveAt(_backStack.Count - 1);
            _here = folder;
        }

        OnHereChanged(folder);
        return folder;
    }

    /// <summary>After a block: the next line must read a warm cache. A new Here is listed; otherwise Here is listed
    /// again, since the block may have changed it (the change feed replaces this later).</summary>
    internal Task AfterBlockAsync(string hereBefore)
    {
        string here = Here;
        return string.Equals(here, hereBefore, StringComparison.OrdinalIgnoreCase) ? _cache.RefreshAsync(here) : _cache.WarmAsync(here);
    }

    private void OnHereChanged(string folder)
    {
        _ = _cache.ResetAsync(folder);
        HereChanged?.Invoke(this, EventArgs.Empty);
    }

    private static BlockInfo Info(Block block) => new(block.Number, block.State, block.ResultCount, block.ItemTypeName);

    private async Task DrainAsync()
    {
        await foreach (Func<Task> work in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                await work().ConfigureAwait(false);
            }
#pragma warning disable CA1031 // The runner reports a command's failure in its block; the queue must outlive any fault.
            catch (Exception)
#pragma warning restore CA1031
            {
            }
        }
    }

    /// <summary>The journal as the strip reads it (AQ-83): what <c>Undo</c> and <c>Undo #n</c> would reverse in this
    /// Console. Reads take the journal's lock briefly and never wait for it to load.</summary>
    private sealed class UndoCache(Session session) : IUndoCache
    {
        public UndoTargetInfo? Latest => session._host.Journal.Read(j => j.LatestEntry(session.Name) is { } e ? session.Target(j, e) : null);

        public UndoTargetInfo? ForBlock(int blockNumber) =>
            session._host.Journal.Read(j => j.FindEntry(session.Name, blockNumber) is { } e ? session.Target(j, e) : null);
    }

    private UndoTargetInfo Target(UndoJournal journal, UndoJournal.Entry entry)
    {
        bool thisRun = entry.RunId == journal.RunId;
        int[] newer;
        lock (_gate)
        {
            newer = thisRun ? [.. _blocks.Where(b => b.Number > entry.BlockNumber).Select(b => b.Number)] : [];
        }

        // Rendered once and kept: the words of an entry don't change while it is shown.
        entry.Text ??= (entry.Unbound ?? entry.Bound) is { } form ? Render(form) : null;
        string text = entry.Text ?? entry.Bound?.Id ?? "a command";
        return new UndoTargetInfo(entry.BlockNumber, thisRun, text, entry.Steps.Count, thisRun && newer.Length == 0)
        {
            NewerBlocks = newer,
            Undone = entry.State == UndoEntryState.Undone,
        };
    }

    /// <summary>The Console's blocks for <c>Stop</c> (build plan 7.5): never the calling block, never a Stop block.</summary>
    private sealed class BlockControl(Session session, int caller) : IBlockControl
    {
        public IReadOnlyList<StoppableBlock> Stoppable
        {
            get
            {
                Block[] blocks;
                lock (session._gate)
                {
                    blocks = [.. session._blocks];
                }

                return [.. blocks.Where(b => b.Number != caller && !IsStop(b)).Reverse().Select(Describe)
                    .Where(b => b.NextAction != StopAction.None)];
            }
        }

        public StoppableBlock? Find(int blockNumber)
        {
            Block? block;
            lock (session._gate)
            {
                block = session._blocks.FirstOrDefault(b => b.Number == blockNumber);
            }

            if (block is null)
            {
                return null;
            }

            StoppableBlock found = Describe(block);
            return block.Number == caller || IsStop(block) ? found with { NextAction = StopAction.None } : found;
        }

        public async ValueTask<StopResult> StopAsync(int blockNumber, CancellationToken cancellationToken)
        {
            Block? block;
            lock (session._gate)
            {
                block = session._blocks.FirstOrDefault(b => b.Number == blockNumber);
            }

            if (block is null || block.Number == caller || IsStop(block))
            {
                return new StopResult(blockNumber, block?.CanonicalText ?? string.Empty, StopAction.None, "Not stopped");
            }

            return await PressAsync(block, cancellationToken).ConfigureAwait(false);
        }

        private static StoppableBlock Describe(Block block) =>
            new(block.Number, block.CanonicalText, block.NextStopAction, block.Lingering.Count);
    }

    /// <summary>Changes the session for a <see cref="Traits.SessionState"/> command (§3.2).</summary>
    internal sealed class Mutator(Session session) : ISessionMutator
    {
        public ValueTask NavigateAsync(string folder, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrEmpty(folder);
            cancellationToken.ThrowIfCancellationRequested();
            session.MoveTo(WindowsPath.Full(session.Here, folder));
            return ValueTask.CompletedTask;
        }

        public ValueTask<string?> BackAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(session.Back());
        }
    }
}
