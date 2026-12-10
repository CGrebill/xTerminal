using XTerminal.Core;
using XTerminal.Core.Language;

namespace XTerminal.UI.Demo;

/// <summary>A documented example of a demo command: a line in default words and the id it must resolve to.
/// Kept as demo data: the public <c>[Example]</c> attribute (architecture §3.3, D-061) arrives with the real
/// modules, and the tests check every example the way XT0107 will.</summary>
/// <param name="Text">The line, in default words.</param>
/// <param name="ExpectedId">The command id the line resolves to.</param>
/// <param name="Description">What the example does.</param>
public sealed record DemoExample(string Text, string ExpectedId, string Description);

/// <summary>The walking skeleton's demo: the registry, a few spellings and a fixed Here that the Console interprets
/// lines against (roadmap M0). App wires it in; M1 replaces it with the real modules and session.</summary>
public static class DemoConsole
{
    // A few spellings (architecture §4.5), so the strip can show the arrow (`ls → List`). Only ids of the demo
    // registry appear here: the Vocabulary refuses rows for unknown ids (XT0108).
    private static readonly string Spellings = """
        { "pack": "demo.spellings", "title": "Demo spellings", "arrow": "always",
          "spellings": [
            { "match": "ls|dir",     "id": "files.list" },
            { "match": "tree",       "id": "files.list", "args": { "Tree": true } },
            { "match": "cd ..",      "id": "core.navigate", "args": { "Up": true } },
            { "match": "cd",         "id": "core.navigate" },
            { "match": "git status", "id": "git.status" },
            { "match": "history",    "id": "core.show-history" },
            { "match": "man {Command}", "id": "docs.help" }
          ] }
        """;

    /// <summary>The demo commands' examples, in default words.</summary>
    public static IReadOnlyList<DemoExample> Examples { get; } =
    [
        new("List", "files.list", "Lists Here."),
        new("List src Tree", "files.list", "Shows src and its subfolders as a tree."),
        new("Navigate src", "core.navigate", "Makes src Here."),
        new("Navigate Up", "core.navigate", "Goes to the parent folder."),
        new("Status", "git.status", "Shows the branch and the changed files."),
        new("Show history", "core.show-history", "Shows the command history."),
        new("Show commands", "docs.show-commands", "Shows every command."),
        new("Help", "docs.help", "Shows the welcome page."),
        new("Help Navigate", "docs.help", "Shows the help for Navigate."),
    ];

    /// <summary>The demo command classes.</summary>
    internal static IReadOnlyList<Type> CommandTypes { get; } =
    [
        typeof(DemoList), typeof(DemoNavigate), typeof(DemoStatus), typeof(DemoShowHistory), typeof(DemoShowCommands),
        typeof(DemoHelp),
    ];

    /// <summary>A registry with the demo commands.</summary>
    public static CommandRegistry CreateRegistry()
    {
        var registry = new CommandRegistry();
        foreach (Type type in CommandTypes)
        {
            registry.Add(type);
        }

        return registry;
    }

    /// <summary>The context the Console interprets lines against: the demo registry, its Vocabulary and the fixed Here.</summary>
    public static ParseContext CreateContext()
    {
        CommandRegistry registry = CreateRegistry();
        IVocabulary vocabulary = VocabularySnapshot.Build(registry, [Spellings], userLayer: null);
        return new ParseContext(registry, vocabulary, new DemoHere().Snapshot);
    }
}
