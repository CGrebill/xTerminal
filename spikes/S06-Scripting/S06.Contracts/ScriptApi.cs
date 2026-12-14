namespace XTerminal.Spikes.S06.Contracts;

/// <summary>A command contributed by a script. Stand-in for the real command base types of §3.2.</summary>
public interface IScriptCommand
{
    /// <summary>Gets the command's word.</summary>
    string Word { get; }

    /// <summary>Runs the command and returns its text items.</summary>
    /// <param name="context">The host services a script may use.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The items the command produced.</returns>
    Task<IReadOnlyList<string>> RunAsync(ScriptContext context, CancellationToken cancellationToken);
}

/// <summary>Host services passed to a running script. Stand-in for <c>CommandContext</c>.</summary>
public sealed class ScriptContext
{
    private static readonly List<Action> Callbacks = [];

    /// <summary>Gets the number of callbacks the host holds for scripts.</summary>
    public static int CallbackCount
    {
        get
        {
            lock (Callbacks)
            {
                return Callbacks.Count;
            }
        }
    }

    /// <summary>Gets or sets the current folder.</summary>
    public string Here { get; set; } = ".";

    /// <summary>
    /// Registers a callback the host keeps until <see cref="ClearCallbacks"/>. A script that does this
    /// keeps its load context alive: it is how the spike shows an unload that fails.
    /// </summary>
    /// <param name="callback">The callback to keep.</param>
    public static void RegisterCallback(Action callback)
    {
        lock (Callbacks)
        {
            Callbacks.Add(callback);
        }
    }

    /// <summary>Drops every callback the host holds.</summary>
    public static void ClearCallbacks()
    {
        lock (Callbacks)
        {
            Callbacks.Clear();
        }
    }
}
