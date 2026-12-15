using XTerminal.Extensibility;

namespace XTerminal.Modules.Tests.Fixtures;

/// <summary>Runs a command object directly with fakes: for outcomes that the language's checks keep a typed line
/// from reaching (a folder that vanished after the line was bound).</summary>
internal sealed class DirectContext : IResultWriter, ISessionSnapshot, IEffects, ISessionMutator
{
    private readonly List<object> _items = [];

    public DirectContext(IFileQueries files, string here = FixtureHost.Here)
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

    public ValueTask NavigateAsync(string folder, CancellationToken cancellationToken)
    {
        Here = folder;
        return ValueTask.CompletedTask;
    }

    public ValueTask<string?> BackAsync(CancellationToken cancellationToken) => ValueTask.FromResult<string?>(null);
}
