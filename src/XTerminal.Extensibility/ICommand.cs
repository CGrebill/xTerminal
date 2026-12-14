namespace XTerminal.Extensibility;

/// <summary>A command that xTerminal can run. Commands are C# classes described by
/// <see cref="CommandAttribute"/> (architecture §3.2).</summary>
public interface ICommand
{
    /// <summary>Runs the command. Every side effect goes through the context's services.</summary>
    ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken);
}
