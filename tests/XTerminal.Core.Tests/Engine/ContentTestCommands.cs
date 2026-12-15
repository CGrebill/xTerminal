using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

// Test commands for the S3 seams: patterns, known folders, content reading and item types. Core.Tests must not
// reference XTerminal.Modules, so these stand in for Find, Open and Copy.

/// <summary>A name search: its pattern's folder part is resolved at bind.</summary>
[Command("Find", Id = "test.find", Summary = "Finds names.")]
[Example("Find *.cs", "Finds C# files.")]
internal sealed class TestFind : ICommand
{
    [Argument(0, Summary = "A name or a pattern")] public required PathPattern Pattern { get; init; }

    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

/// <summary>A content search: its <c>Matching</c> pattern stays a bare name.</summary>
[Command("Find", Id = "test.find-text", Summary = "Finds text.")]
[Example("Find \"x\"", "Finds x.")]
internal sealed class TestFindText : ICommand
{
    [Argument(0, Summary = "The text")] public required SearchText Text { get; init; }

    [Option(Summary = "Only files whose names match")] public PathPattern? Matching { get; init; }

    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

/// <summary>An open that records what it opened through the shell.</summary>
[Command("Open", Id = "test.open", Summary = "Opens a file.")]
[Example("Open README.md", "Opens README.md.")]
internal sealed class TestOpen : ICommand
{
    [Argument(0, Summary = "The file or folder"), MustExist] public required FileOrFolder Target { get; init; }

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        await context.Shell.OpenAsync(Target.Value, cancellationToken);
        context.Out.Summary("Opened " + Target.Value);
    }
}

/// <summary>A copy, for binding a known folder as a destination.</summary>
[Command("Copy", Id = "test.copy", Summary = "Copies.")]
[Example("Copy README.md src", "Copies README.md into src.")]
internal sealed class TestCopy : ICommand
{
    [Argument(0, Summary = "What to copy")] public required IReadOnlyList<FileOrFolder> Targets { get; init; }

    [Argument(1, Summary = "Where to"), Role(Role.Goal, Summary = "Where to")] public required FolderPath Destination { get; init; }

    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

/// <summary>Reads a file's content, declaring <see cref="Traits.ReadsContent"/>.</summary>
[Command("Read", Id = "test.read", Summary = "Reads a file.", Traits = Traits.ReadsContent)]
[Example("Read README.md", "Reads README.md.")]
internal sealed class TestRead : ICommand
{
    [Argument(0, Summary = "The file")] public required FilePath File { get; init; }

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        using Stream content = await context.Files.OpenReadAsync(File.Value, cancellationToken);
        using TextReader reader = new StreamReader(content);
        context.Out.Summary(await reader.ReadToEndAsync(cancellationToken));
    }
}

/// <summary>Reads a file's content without declaring <see cref="Traits.ReadsContent"/>.</summary>
[Command("Sample", Id = "test.sample", Summary = "Samples a file.")]
[Example("Sample README.md", "Samples README.md.")]
internal sealed class TestSample : ICommand
{
    [Argument(0, Summary = "The file")] public required FilePath File { get; init; }

    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        using Stream content = await context.Files.OpenReadAsync(File.Value, cancellationToken);
        context.Out.Summary("read");
    }
}

/// <summary>The content test commands, with item types whose default action is <c>test.open</c>.</summary>
internal sealed class ContentTestModule : IModule
{
    public ModuleInfo Info { get; } = new("test", "1.0");

    public void Register(IModuleBuilder builder) => builder
        .AddCommands(typeof(TestFind), typeof(TestFindText), typeof(TestOpen), typeof(TestCopy), typeof(TestRead), typeof(TestSample), typeof(TestList))
        .AddItemType<FileEntry>("xt.test.entry", t => t.Noun("File")
            .Column("Name", f => f.Name)
            .Column("Size", f => f.Length, ColumnFormat.Bytes)
            .Column("Modified", f => f.LastWriteTime)
            .DefaultAction("test.open"))
        .AddItemType<TextMatch>("xt.test.text-match", t => t.Noun("Match").Column("File", m => m.Path).Column("Line", m => m.Line).DefaultAction("test.open"))
        .AddItemType<LinkItem>("xt.link", t => t.Noun("Link").DefaultAction("test.open"));
}

/// <summary>A module whose item types break a rule, chosen by <paramref name="fault"/>.</summary>
internal sealed class FaultyItemTypeModule(string fault) : IModule
{
    public ModuleInfo Info { get; } = new("test", "1.0");

    public void Register(IModuleBuilder builder)
    {
        builder.AddCommands(typeof(TestFind), typeof(TestOpen));
        switch (fault)
        {
            case "duplicate id":
                builder.AddItemType<FileEntry>("xt.test.entry", t => t.DefaultAction("test.open"))
                    .AddItemType<LinkItem>("xt.test.entry", t => t.DefaultAction("test.open"));
                break;
            case "type twice":
                builder.AddItemType<FileEntry>("xt.test.entry", t => t.DefaultAction("test.open"))
                    .AddItemType<FileEntry>("xt.test.other", t => t.DefaultAction("test.open"));
                break;
            case "subject not a path":
                builder.AddItemType<FileEntry>("xt.test.entry", t => t.DefaultAction("test.find"));
                break;
            case "unknown command":
                builder.AddItemType<FileEntry>("xt.test.entry", t => t.DefaultAction("test.nothing"));
                break;
            case "bad id":
                builder.AddItemType<FileEntry>("files.entry", t => t.Noun("File"));
                break;
            default:
                throw new InvalidOperationException("Unknown fault: " + fault);
        }
    }
}
