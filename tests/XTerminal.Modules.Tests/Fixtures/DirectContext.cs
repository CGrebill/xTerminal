using XTerminal.Core.Content;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Tests.Fixtures;

/// <summary>Runs a command object directly with fakes: for outcomes that the language's checks keep a typed line
/// from reaching (a folder that vanished after the line was bound).</summary>
internal sealed class DirectContext : IResultWriter, ISessionSnapshot, IEffects, ISessionMutator, IProgressReporter, IUserInteraction, IProgressLane,
    IProcessRunner
{
    private readonly List<object> _items = [];

    public DirectContext(IFileQueries files, string here = FixtureHost.Here, IShellOpen? shell = null)
    {
        Here = here;
        Context = new CommandContext
        {
            Session = this,
            Invocation = new InvocationInfo(Invoker.User, Provenance.BuiltIn, 1, RunMode.Run),
            Out = this,
            Files = files,
            Effects = this,
            SessionState = this,
            Progress = this,
            User = this,
            Text = new TextFileCodec(1252),
            Shell = shell ?? new FakeShellOpen(),
            Processes = this,
        };
    }

    public CommandContext Context { get; }

    public IReadOnlyList<object> Items => _items;

    public string? SummaryText { get; private set; }

    public string ConsoleName => "app";

    public string Here { get; private set; }

    public string Home => FixtureHost.Home;

    public IReadOnlyDictionary<string, string> Environment { get; } = new Dictionary<string, string>();

    public RunMode Mode => RunMode.Run;

    public void Write<T>(T item)
        where T : notnull => _items.Add(item);

    public void WriteMany<T>(IEnumerable<T> items)
        where T : notnull => _items.AddRange(items.Select(item => (object)item));

    public void Message(Severity severity, string text) => _items.Add(new MessageItem(severity, text));

    public void Summary(string text) => SummaryText = text;

    public ValueTask RecordUndoAsync(IUndoAction action, CancellationToken cancellationToken) => ValueTask.CompletedTask;

    // Commands that change files are tested through a host, whose effects service is the real one.
    public ValueTask<FileEntry> CreateFolderAsync(string folder, CancellationToken cancellationToken) => throw new NotSupportedException();

    public ValueTask<FileEntry> CopyFileAsync(string source, string destination, bool overwrite, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ValueTask<FileEntry> MoveAsync(string source, string destination, CancellationToken cancellationToken) => throw new NotSupportedException();

    public ValueTask<DeleteOutcome> DeleteAsync(string target, DeleteMode mode, CancellationToken cancellationToken) => throw new NotSupportedException();

    // Commands that run programs are tested through a host with the fake launcher.
    public ValueTask<ProcessExit> RunChangingAsync(ProcessSpec spec, IProcessObserver? observer, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ValueTask<IReadOnlyList<string>> FindProgramAsync(string program, string workingFolder, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public IRunningProcess StartCaptured(ProcessSpec spec, CancellationToken cancellationToken) => throw new NotSupportedException();

    public IProgressLane Begin(string label, long? total = null) => this;

    public void Report(long done, string? detail = null)
    {
    }

    public void Dispose()
    {
    }

    public ValueTask<bool> ConfirmAsync(ConfirmRequest request, CancellationToken cancellationToken) => ValueTask.FromResult(false);

    public ValueTask NavigateAsync(string folder, CancellationToken cancellationToken)
    {
        Here = folder;
        return ValueTask.CompletedTask;
    }

    public ValueTask<string?> BackAsync(CancellationToken cancellationToken) => ValueTask.FromResult<string?>(null);
}
