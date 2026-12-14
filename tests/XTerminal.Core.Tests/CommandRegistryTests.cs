using XTerminal.Extensibility;

namespace XTerminal.Core.Tests;

public sealed class CommandRegistryTests
{
    [Command("Status", Id = "test.status", Summary = "Shows a test status.")]
    private sealed class StatusCommand : ICommand
    {
        public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    [Fact]
    public void AddAssembly_reads_attributed_commands()
    {
        var registry = new CommandRegistry();
        registry.AddAssembly(typeof(CommandRegistryTests).Assembly);

        CommandDescriptor? status = registry.Find("test.status");

        Assert.NotNull(status);
        Assert.Equal("Status", status.Word);
        Assert.Equal(Safety.ReadOnly, status.Safety);
    }

    [Fact]
    public void Duplicate_ids_are_refused()
    {
        var registry = new CommandRegistry();
        var descriptor = new CommandDescriptor("test.x", "X", null, "X.", Safety.ReadOnly, typeof(StatusCommand));
        registry.Add(descriptor);

        Assert.Throws<InvalidOperationException>(() => registry.Add(descriptor));
    }
}
