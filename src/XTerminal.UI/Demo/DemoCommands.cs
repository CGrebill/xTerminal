using XTerminal.Extensibility;

namespace XTerminal.UI.Demo;

// The walking skeleton's demo registry (roadmap M0): a handful of read-only commands, so the interpretation
// strip has something to interpret. Their ids and shapes are the ones the language golden tests use. Nothing runs
// them: commands run from M1, when the real modules replace this file.

/// <summary>The base of the demo commands. Running one is refused: the skeleton only interprets lines.</summary>
internal abstract class DemoCommand : ICommand
{
    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) =>
        ValueTask.FromException(new NotSupportedException("The walking skeleton doesn't run commands yet (M1)."));
}

[Command("List", Id = "files.list", Summary = "Lists a folder's contents.")]
internal sealed class DemoList : DemoCommand
{
    [Argument(0, Summary = "The folder; Here by default"), MustExist] public FolderPath? Folder { get; init; }

    [Option(Summary = "Show subfolders as a tree")] public bool Tree { get; init; }

    [Option(Summary = "Include hidden files")] public bool IncludeHidden { get; init; }
}

[Command("Navigate", Id = "core.navigate", Summary = "Changes Here.")]
internal sealed class DemoNavigate : DemoCommand
{
    [Argument(0, Summary = "The folder to go to"), MustExist] public FolderPath? Target { get; init; }

    [Keyword("Up", Summary = "Go to the parent folder")] public bool Up { get; init; }

    [Keyword("Back", Summary = "Go to the previous folder")] public bool Back { get; init; }

    [Keyword("Home", Summary = "Go to the home folder")] public bool Home { get; init; }
}

[Command("Status", Id = "git.status", Summary = "Shows the repository's branch and changed files.")]
internal sealed class DemoStatus : DemoCommand
{
}

[Command("Show", Kind = "history", Id = "core.show-history", Summary = "Shows the command history.")]
internal sealed class DemoShowHistory : DemoCommand
{
}

[Command("Show", Kind = "commands", Id = "docs.show-commands", Summary = "Shows every command.")]
internal sealed class DemoShowCommands : DemoCommand
{
}

[Command("Help", Id = "docs.help", Summary = "Shows help; with no argument, the welcome page.")]
internal sealed class DemoHelp : DemoCommand
{
    [Argument(0, Summary = "The command")] public CommandRef? Command { get; init; }
}
