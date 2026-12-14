namespace XTerminal.Spikes.S10.Model;

/// <summary>One parameter of a stand-in command: name, JSON type ("string" or "boolean"), required or not.</summary>
internal sealed record Parameter(string Name, string Type, bool Required, string Summary);

/// <summary>
/// A stand-in command descriptor in default words (architecture §9.6, §8.3): fixed id, template, summary, one
/// example. Only what the shortlist and the grammar need.
/// </summary>
internal sealed record CommandInfo(string Id, string Template, string Summary, string Example, IReadOnlyList<Parameter> Parameters);

/// <summary>One eval request: what the user types after <c>?</c>, the shortlist it gets and the expected id.</summary>
internal sealed record EvalItem(string Request, string Shortlist, string ExpectedId, IReadOnlyDictionary<string, string> ExpectedArgs);

/// <summary>The stand-in commands, the two shortlists and the first eval set (20 requests).</summary>
internal static class Catalogue
{
    private static readonly Parameter Folder = new("folder", "string", true, "A folder, relative to Here");
    private static readonly Parameter Path = new("path", "string", true, "A file or folder, relative to Here");
    private static readonly Parameter Branch = new("branch", "string", true, "A branch name");

    /// <summary>All stand-in commands, keyed by id. No user-only command is here (AGENTS.md rule 5).</summary>
    public static readonly IReadOnlyDictionary<string, CommandInfo> Commands = new[]
    {
        new CommandInfo("files.list", "List [folder] [IncludeHidden]", "List a folder's contents (Here by default)", "List src",
            [Folder with { Required = false }, new Parameter("IncludeHidden", "boolean", false, "Also list hidden files")]),
        new CommandInfo("core.navigate", "Navigate <folder>", "Change Here to another folder (Up for the parent folder)", "Navigate src",
            [Folder]),
        new CommandInfo("files.find", "Find <pattern>", "Find files and folders by name or wildcard pattern", "Find *.csproj",
            [new Parameter("pattern", "string", true, "A name or wildcard pattern")]),
        new CommandInfo("files.find-text", "Find \"<text>\"", "Find files whose content contains the quoted text", "Find \"TODO\"",
            [new Parameter("text", "string", true, "The text to look for")]),
        new CommandInfo("files.delete", "Delete <path>", "Delete a file or folder (to the Recycle Bin)", "Delete bin",
            [Path]),
        new CommandInfo("files.view", "View <file>", "Show a file's content", "View README.md",
            [new Parameter("file", "string", true, "A file, relative to Here")]),
        new CommandInfo("git.status", "Status", "Repository state: branch and changed files", "Status", []),
        new CommandInfo("git.commit", "Commit \"<message>\"", "Record the staged changes with a message", "Commit \"Fix login\"",
            [new Parameter("message", "string", true, "The commit message")]),
        new CommandInfo("git.switch", "Switch <branch>", "Make another existing branch current", "Switch main",
            [Branch]),
        new CommandInfo("git.create-branch", "Create branch <branch>", "Create a new branch", "Create branch feature",
            [Branch]),
        new CommandInfo("git.delete-branch", "Delete branch <branch>", "Delete a branch", "Delete branch feature",
            [Branch]),
        new CommandInfo("git.push", "Push", "Send local commits to the remote", "Push", []),
        new CommandInfo("core.show-history", "Show history", "Show the commands run before", "Show history", []),
    }.ToDictionary(c => c.Id);

    /// <summary>Two shortlists of 8 ids, as the search index would return them. A request uses one of them.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Shortlists = new Dictionary<string, string[]>
    {
        ["A"] = ["files.list", "core.navigate", "files.find", "files.find-text", "files.delete", "files.view", "git.status", "git.commit"],
        ["B"] = ["git.status", "git.switch", "git.create-branch", "git.delete-branch", "git.commit", "git.push", "files.delete", "core.show-history"],
    };

    /// <summary>The first eval set: 20 requests, expected ids in default words (architecture §9.6).</summary>
    public static readonly IReadOnlyList<EvalItem> Eval =
    [
        Item("what's in this folder?", "A", "files.list"),
        Item("show me the hidden files here too", "A", "files.list", ("IncludeHidden", "true")),
        Item("go into the src folder", "A", "core.navigate", ("folder", "src")),
        Item("take me up to the parent folder", "A", "core.navigate"),
        Item("find all the csproj files", "A", "files.find", ("pattern", "csproj")),
        Item("which files mention TODO?", "A", "files.find-text", ("text", "TODO")),
        Item("search the code for ConnectionString", "A", "files.find-text", ("text", "ConnectionString")),
        Item("get rid of the bin folder", "A", "files.delete", ("path", "bin")),
        Item("remove notes.txt", "A", "files.delete", ("path", "notes.txt")),
        Item("show me what's inside README.md", "A", "files.view", ("file", "README.md")),
        Item("what have I changed?", "A", "git.status"),
        Item("commit my work with the message fix login bug", "A", "git.commit", ("message", "fix login bug")),
        Item("is my repository clean?", "B", "git.status"),
        Item("switch to the main branch", "B", "git.switch", ("branch", "main")),
        Item("start a new branch called feature-login", "B", "git.create-branch", ("branch", "feature-login")),
        Item("delete the old-ui branch", "B", "git.delete-branch", ("branch", "old-ui")),
        Item("upload my commits to the server", "B", "git.push"),
        Item("what commands did I run earlier?", "B", "core.show-history"),
        Item("check out develop", "B", "git.switch", ("branch", "develop")),
        Item("delete temp.log", "B", "files.delete", ("path", "temp.log")),
    ];

    private static EvalItem Item(string request, string shortlist, string id, params (string Key, string Value)[] args) =>
        new(request, shortlist, id, args.ToDictionary(a => a.Key, a => a.Value));
}
