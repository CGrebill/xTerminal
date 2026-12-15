using System.Reflection;
using XTerminal.Core;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary>The registry validation test (architecture §10.7, AGENTS.md rules 6 to 8): the analyzer rules XT0101 to
/// XT0109 checked on every command of the real modules until the analyzers ship (D-075).</summary>
public sealed class RegistryValidationTests
{
    /// <summary>The 58 approved command words (§9.6, D-073).</summary>
    private static readonly HashSet<string> ApprovedWords = new(StringComparer.Ordinal)
    {
        "List", "View", "Show", "Status", "Find", "Open", "Edit", "Approve", "Deny", "Navigate", "Create", "Copy", "Move",
        "Rename", "Delete", "Add", "Remove", "Update", "Install", "Uninstall", "Stage", "Unstage", "Commit", "Discard",
        "Switch", "Push", "Pull", "Fetch", "Stash", "Unstash", "Continue", "Cancel", "Compare", "Build", "Clean",
        "Publish", "Restore", "Test", "Run", "Watch", "Stop", "Undo", "Clear", "Close", "Focus", "Gather", "Set",
        "Refresh", "Import", "Export", "Save", "Filter", "Share", "Collapse", "Expand", "Help", "Explain", "Trust",
    };

    /// <summary>The closed set of role words (language §4.1, AQ-07).</summary>
    private static readonly string[] RoleWords = ["To", "Into", "From", "In", "At", "With", "Using", "As"];

    private static readonly CommandHost Host = FixtureHost.Build();

    public static TheoryData<string> CommandIds => [.. Host.Registry.Commands.Select(c => c.Id)];

    [Fact]
    public void The_word_list_has_58_words() => Assert.Equal(58, ApprovedWords.Count);

    [Fact]
    public void The_modules_register_the_slice_4_commands()
    {
        Assert.Equal(
            ["core.navigate", "core.undo", "core.show-history", "core.create-checkpoint", "core.undo-checkpoint",
             "core.run-program", "core.find-program", "console.stop",
             "files.list", "files.copy", "files.move", "files.rename", "files.delete", "files.create-folder",
             "files.find", "files.find-text", "files.view", "files.open", "files.compare"],
            Host.Registry.Commands.Select(c => c.Id));
        Assert.Equal(19, Host.Registry.Commands.Count);
        Assert.Equal(Provenance.Core, Host.Registry.Find("core.navigate")!.Provenance);
        Assert.Equal(Provenance.Core, Host.Registry.Find("console.stop")!.Provenance);
        Assert.Equal("console", Host.Registry.Find("console.stop")!.Module?.Id);
        Assert.Equal(Provenance.BuiltIn, Host.Registry.Find("files.list")!.Provenance);
        Assert.Equal("core", Host.Registry.Find("core.navigate")!.Module?.Id);
        Assert.Equal("files", Host.Registry.Find("files.list")!.Module?.Id);
    }

    [Fact]
    public void Every_command_class_in_the_modules_is_registered() =>
        Assert.Equal(
            typeof(XTerminal.Modules.Core.CoreModule).Assembly.GetTypes()
                .Where(t => t.GetCustomAttribute<CommandAttribute>() is not null).Select(t => t.FullName).Order(),
            Host.Registry.Commands.Select(c => c.CommandType.FullName).Order());

    [Theory]
    [MemberData(nameof(CommandIds))]
    public void XT0101_the_word_is_approved(string id)
    {
        CommandDescriptor command = Host.Registry.Find(id)!;

        Assert.Contains(command.Word, ApprovedWords);
        Assert.Matches("^[a-z]+\\.[a-z]+(-[a-z]+)*$", command.Id);
        Assert.StartsWith(ModuleOf(command) + ".", command.Id, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(CommandIds))]
    public void XT0102_kind_words_are_plain_unique_and_not_options(string id)
    {
        CommandDescriptor command = Host.Registry.Find(id)!;
        if (command.Kind is not { } kind)
        {
            return;
        }

        Assert.Matches("^[a-z]+$", kind);
        Assert.Single(Host.Registry.Commands, c => c.Word == command.Word && c.Kind == kind);
        Assert.DoesNotContain(kind, RoleWords, StringComparer.OrdinalIgnoreCase);
        Assert.Null(SpecialWords.Find(kind));
        IEnumerable<string> optionWords = Host.Registry.Commands.Where(c => c.Word == command.Word).SelectMany(c => c.Parameters)
            .Where(p => p.IsOptionLike).SelectMany(p => p.IsKeyword ? p.Keywords : [p.Name]);
        Assert.DoesNotContain(optionWords, word => string.Equals(word, kind, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [MemberData(nameof(CommandIds))]
    public void XT0104_option_names_are_whole_positive_words(string id)
    {
        CommandDescriptor command = Host.Registry.Find(id)!;
        string[] kinds = [.. Host.Registry.Commands.Where(c => c.Word == command.Word && c.Kind is not null).Select(c => c.Kind!)];
        foreach (ParameterDescriptor option in command.Parameters.Where(p => p.IsOptionLike))
        {
            IEnumerable<string> words = option.IsKeyword ? option.Keywords : [option.Name];
            foreach (string word in words)
            {
                Assert.Matches("^[A-Z][a-z]+([A-Z][a-z]+)*$", word);
                Assert.False(word.StartsWith("No", StringComparison.Ordinal) && word.Length > 2 && char.IsUpper(word[2]), $"{id}: {word} is negative.");
                Assert.DoesNotContain(word, RoleWords, StringComparer.OrdinalIgnoreCase);
                Assert.DoesNotContain(word, kinds, StringComparer.OrdinalIgnoreCase);

                // Keywords are left out of the special-word check: Navigate's Home keyword is the special word Home,
                // which D-089 item 3 names. Whether XT0104 covers keywords is open for the owner.
                if (!option.IsKeyword)
                {
                    Assert.Null(SpecialWords.Find(word));
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(CommandIds))]
    public async Task XT0105_safety_is_declared_and_changes_have_a_preview(string id)
    {
        CommandDescriptor command = Host.Registry.Find(id)!;
        CommandAttribute attribute = command.CommandType.GetCustomAttribute<CommandAttribute>()!;

        // Declared, not left to the attribute's default (AGENTS.md rule 4: every command declares Safety).
        Assert.Contains(command.CommandType.GetCustomAttributesData().Single(a => a.AttributeType == typeof(CommandAttribute)).NamedArguments,
            a => a.MemberName == nameof(CommandAttribute.Safety));
        Assert.True(Enum.IsDefined(attribute.Safety));
        if (command.Safety == Safety.ReadOnly)
        {
            return;
        }

        // The first example, run in Preview against a fresh fixture that has a change and a checkpoint to undo, plans at
        // least one change and changes nothing.
        CancellationToken token = TestContext.Current.CancellationToken;
        InMemoryFileSystem files = FixtureHost.Files();
        var recycleBin = new FakeRecycleBin(files);
        // A program that runs until it is stopped gives Stop All something to plan; the test stops it before the host goes.
        FakeProcessLauncher launcher = FixtureHost.Launcher();
        using CommandHost host = FixtureHost.Build(files, recycleBin: recycleBin, launcher: launcher);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: token);
        try
        {
            await FixtureHost.RunAsync(host, session, "Create checkpoint \"before cleanup\"", token);
            Assert.Equal(BlockState.Succeeded, (await FixtureHost.RunAsync(host, session, "Create folder seeded", token)).State);
            Assert.Equal(BlockState.Running, (await FixtureHost.StartRunningAsync(host, session, "Run dotnet watch", token)).State);
            string before = files.Snapshot();
            int launched = launcher.Processes.Count;

            string line = command.Examples[0].Text;
            Interpretation interpretation = await FixtureHost.InterpretAsync(host, session, line, token);
            BindResult bound = host.Language.Bind(interpretation.Top!, session.CreateParseContext());
            Assert.True(bound.Succeeded, line);
            IBlock block = host.Runner.Start(bound.Command!, session, new InvocationInfo(Invoker.User, command.Provenance, 0, RunMode.Preview));
            await FixtureHost.CompleteAsync(block, answer: null, token);

            Assert.Equal(BlockState.Previewed, block.State);
            Assert.Contains(block.Plan.Slice(0, int.MaxValue), item => item is PlannedChange);
            Assert.Equal(before, files.Snapshot());
            Assert.Equal(0, recycleBin.Count);
            Assert.Equal(launched, launcher.Processes.Count);
            Assert.All(launcher.Processes, p => Assert.Equal(0, p.Interrupts));
        }
        finally
        {
            await session.StopAllAsync(token);
        }
    }

    [Theory]
    [MemberData(nameof(CommandIds))]
    public void XT0106_the_command_and_every_parameter_have_a_summary(string id)
    {
        CommandDescriptor command = Host.Registry.Find(id)!;

        Assert.False(string.IsNullOrWhiteSpace(command.Summary));
        Assert.All(command.Parameters, p => Assert.False(string.IsNullOrWhiteSpace(p.Summary), $"{id}.{p.Name} has no summary."));
    }

    [Theory]
    [MemberData(nameof(CommandIds))]
    public async Task XT0107_every_example_runs_and_round_trips(string id)
    {
        CommandDescriptor command = Host.Registry.Find(id)!;
        ISession session = await FixtureHost.SessionAsync(Host, cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotEmpty(command.Examples);

        // A block #1, for `Undo #1`.
        await FixtureHost.RunAsync(Host, session, "List", TestContext.Current.CancellationToken);

        foreach (ExampleDescriptor example in command.Examples)
        {
            Assert.False(string.IsNullOrWhiteSpace(example.Description));
            Interpretation interpretation = await FixtureHost.InterpretAsync(Host, session, example.Text, TestContext.Current.CancellationToken);
            // Enter runs it, or confirms it when it is Destructive (`Delete docs Permanently`).
            EnterAction expected = interpretation.Top?.Safety == Safety.Destructive ? EnterAction.Confirm : EnterAction.Run;
            Assert.True(interpretation.Enter == expected, $"{example.Text}: {string.Join(" ", interpretation.Strip)}");
            Assert.Equal(command.Id, interpretation.Top!.Form.Id);

            // In default words: the command itself, not a spelling (`ls src`) that happens to reach it.
            Assert.Equal(CandidateSource.Command, interpretation.Top.Source);
            Assert.Null(interpretation.Top.Spelling);

            // Exit criterion 3: the canonical text parses back to the same form.
            CommandForm form = interpretation.Top.Form;
            RenderResult rendered = Host.Language.ToCanonicalText(form, session.CreateParseContext());
            Assert.True(rendered.Succeeded, rendered.Problem);
            Assert.Equal(form.ToJson(), Host.Language.Interpret(rendered.Text, session.CreateParseContext()).Top?.Form.ToJson());

            // And it binds.
            Assert.True(Host.Language.Bind(interpretation.Top, session.CreateParseContext()).Succeeded, example.Text);
        }
    }

    [Theory]
    [MemberData(nameof(CommandIds))]
    public void XT0109_no_user_only_command_yet(string id) =>
        Assert.False(Host.Registry.Find(id)!.UserOnly);

    private static string ModuleOf(CommandDescriptor command) => command.Id switch
    {
        _ when command.CommandType.Namespace!.EndsWith(".Core", StringComparison.Ordinal) => "core",
        _ when command.CommandType.Namespace!.EndsWith(".Files", StringComparison.Ordinal) => "files",
        _ when command.CommandType.Namespace!.EndsWith(".Console", StringComparison.Ordinal) => "console",
        _ => "?",
    };

    [Fact]
    public void XT0201_item_types_are_well_formed_and_their_actions_are_commands()
    {
        Assert.Equal(["xt.files.entry", "xt.files.text-match", "xt.link"], Host.ItemTypes.Registered.Select(t => t.Id));
        Assert.Equal(Host.ItemTypes.Registered.Count, Host.ItemTypes.Registered.Select(t => t.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(Host.ItemTypes.Registered, type =>
        {
            Assert.Matches(@"^xt\.([a-z]+\.)?[a-z]+(-[a-z]+)*$", type.Id);
            Assert.False(string.IsNullOrWhiteSpace(type.Noun));
            Assert.Equal("files", type.Module?.Id);
            if (type.DefaultAction is { } action)
            {
                Assert.NotNull(Host.Registry.Find(action));
            }
        });
        Assert.Equal(["Name", "Size", "Modified"], Host.ItemTypes.For(typeof(FileEntry)).Columns.Select(c => c.Name));
        Assert.Equal("files.open", Host.ItemTypes.For(typeof(FileEntry)).DefaultAction);
        Assert.Equal("files.open", Host.ItemTypes.For(typeof(TextMatch)).DefaultAction);
        Assert.Equal("files.open", Host.ItemTypes.For(typeof(LinkItem)).DefaultAction);
    }
}
