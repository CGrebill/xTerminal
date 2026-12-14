using XTerminal.Core.Language;
using XTerminal.UI.Demo;

namespace XTerminal.UI.Tests;

/// <summary>The demo registry is held to the docs-metadata rule (AGENTS.md rule 8, D-061): every command has a
/// summary and at least one example, and every example resolves to its declared id and is runnable (the XT0107
/// check, until the analyzers exist).</summary>
public sealed class DemoConsoleTests
{
    private static readonly ParseContext Context = DemoConsole.CreateContext();

    public static TheoryData<string, string> Examples()
    {
        var data = new TheoryData<string, string>();
        foreach (DemoExample example in DemoConsole.Examples)
        {
            data.Add(example.Text, example.ExpectedId);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public void Every_example_resolves_to_its_id_and_would_run(string text, string expectedId)
    {
        Interpretation interpretation = new CommandLanguage().Interpret(text, Context);

        Assert.Equal(EnterAction.Run, interpretation.Enter);
        Assert.NotNull(interpretation.Top);
        Assert.Equal(expectedId, interpretation.Top.Form.Id);
        Assert.True(interpretation.Top.Runnable);
    }

    [Fact]
    public void Every_command_has_a_summary_and_an_example()
    {
        foreach (Core.CommandDescriptor command in Context.Registry.Commands)
        {
            Assert.False(string.IsNullOrWhiteSpace(command.Summary), command.Id);
            Assert.Contains(DemoConsole.Examples, example => example.ExpectedId == command.Id);
        }
    }

    [Fact]
    public void Every_demo_command_is_read_only()
    {
        Assert.All(Context.Registry.Commands, command => Assert.Equal(Extensibility.Safety.ReadOnly, command.Safety));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?")]
    [InlineData("? list my files")]
    [InlineData("\"unbalanced")]
    [InlineData("..")]
    [InlineData("README.md")]
    [InlineData("a | b")]
    [InlineData("Delete bin")]
    [InlineData("#1")]
    [InlineData("Stat")]
    public void Any_line_interprets_without_throwing_and_makes_a_block(string line)
    {
        Interpretation interpretation = new CommandLanguage().Interpret(line, Context);

        ConsoleBlock block = ConsoleBlock.From(1, line, interpretation, Context.Registry);

        Assert.NotEmpty(block.Summary);
    }
}
