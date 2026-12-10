using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Language;

// Test command descriptors for the language golden tests (architecture §10.7, roadmap M0 exit
// criterion 3). They mirror the built-in commands the §4.4, §4.3 and §4.5 examples use: the same
// default words, kinds, ids, parameter names and safety. They are fixtures, not the built-ins:
// the real commands arrive with their modules (M1, M2). Only commands and kinds the golden cases
// use are declared (D-048).
//
// Ids. Documented ids are used verbatim (architecture §7 module lists, §13.10 C1,
// proposals/vocabulary.md §11): core.navigate, core.find-program, console.clear, editor.edit,
// files.*, git.status, git.stage, git.commit, git.compare, git.show-commits, git.switch,
// git.delete-branch, project.build, settings.set.
// Every other id below is PROVISIONAL, a test-fixture id made by applying
// <module>.<word>[-<kind>] mechanically. Ids are a stable contract (§3.1, C4), so the owner
// confirms them before any built-in ships with them:
//
// | Id                       | Line                      | Note                                         |
// | ------------------------ | ------------------------- | -------------------------------------------- |
// | project.test             | Test                      |                                              |
// | project.restore          | Restore                   |                                              |
// | project.run-project      | Run, Run project app      | optional kind `project` (KindOptional)       |
// | project.watch            | Watch, Watch .\Test       |                                              |
// | core.run-program         | Run program app, npm ...  | optional kind `program`; the process layer   |
// | core.watch               | Watch Test                | CommandLine reading (OP-08)                  |
// | core.undo                | Undo #12                  |                                              |
// | core.show-history        | Show history              |                                              |
// | console.run              | Run #14                   | block replay (AQ-99)                         |
// | console.watch            | Watch #12                 | live panel (AQ-100)                          |
// | console.copy             | Copy #12                  | block to the clipboard                       |
// | console.compare          | Compare #12 #14           | two runs                                     |
// | console.close            | Close, exit               |                                              |
// | docs.help                | Help, Help Delete branch  |                                              |
// | docs.show-commands       | Show commands             |                                              |
// | git.show-branches        | Show branches             |                                              |
// | git.create-branch        | Create branch x Switch    |                                              |
// | git.push                 | Push                      |                                              |
// | git.discard              | Discard a.cs              | Destructive (§3.4)                           |
// | git.cancel               | Cancel                    | AQ-96                                        |
// | packages.add/remove/update | Add, Remove, Update     | provider-neutral like project.build (D-049)  |
// | packages.find-package    | Find package Serilog      |                                              |
// | environment.set          | Set NAME=value            | Assignment reading of Set                    |
// | ui.switch-mode           | Switch mode HUD           |                                              |
// | system.show-usage        | Show usage                | AQ-98                                        |
// | system.show-system       | Show system               |                                              |
// | app.show-updates         | Show updates              |                                              |
//
// Extensibility members these descriptors assume (none exist yet besides ICommand, Safety and
// the Word/Kind/Id/Summary/Safety members of CommandAttribute). Names come from §3.2-§3.4
// unless marked INVENTED (the spec gives the concept but no name):
//
// - CommandAttribute: + KindOptional (bool, §3.4), + Reversible (Reversible, §3.4), + UserOnly.
// - enum Reversible { Always, WhenJournaled, Never } (§3.4, D-050).
// - ArgumentAttribute(int position) { Summary } (§3.3) for positional parameters.
// - RoleAttribute(Role role) { Summary } and enum Role { Goal, Source, Position, Instrument, Format }
//   (§3.3, §4.1: To/Into, From, In/At, With/Using, As). `Format` for `As` is INVENTED.
// - OptionAttribute { Summary, Safety } (§3.3): bool = flag word, other types = word + value.
//   Safety is the level the option raises the command to when set (§3.4 "options may only
//   raise"); the property name is INVENTED.
// - MustExistAttribute (§3.3 [MustExist]): the value must name something that exists Here
//   (paths through the path cache; packages through the package cache).
// - KeywordAttribute(params string[] words) { Summary } on a bool property: INVENTED. §4.1 has
//   per-command keywords (Up, Back, Home, All, Failed, Changed) that "fill options" (§4.2 binding
//   step 2), and a keyword may accept two words. In id forms a keyword is an option set to true.
// - RawTailAttribute: INVENTED. Marks the `Run <program>` argument list that takes the rest of
//   the line as raw text split by CommandLineToArgvW rules (§4.1 program_form).
// - Value types (§3.3, §4.2): Text, SearchText, FilePath, FolderPath, FileOrFolder, PathPattern,
//   ProjectPath, Branch, BlockRef, CommandRef, CommandLine, PackageId, SettingKey,
//   EnvAssignment, FileLocation, TestFilter, Choice<TEnum>. ProgramRef (a program word or an
//   executable path, §4.2 "program name" and "executable paths") is INVENTED.
//   FileLocation is assumed to accept a plain path as well as `path:line` (Stage takes "Path or
//   Location", §9.6).
// - `Preview` is the universal option of every non-ReadOnly command (§3.5); it isn't declared.

/// <summary>Base for test commands: they are parsed and bound, never run.</summary>
internal abstract class TestCommand : ICommand
{
    public ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

/// <summary>Every test command type, registered by the golden test host.</summary>
internal static class TestCommands
{
    public static readonly IReadOnlyList<Type> All =
    [
        typeof(CoreNavigate), typeof(CoreFindProgram), typeof(CoreRunProgram), typeof(CoreWatch),
        typeof(CoreUndo), typeof(CoreShowHistory),
        typeof(ConsoleRun), typeof(ConsoleWatch), typeof(ConsoleCopy), typeof(ConsoleCompare),
        typeof(ConsoleClear), typeof(ConsoleClose),
        typeof(FilesList), typeof(FilesView), typeof(FilesFind), typeof(FilesFindText), typeof(FilesCopy),
        typeof(FilesDelete), typeof(FilesOpen), typeof(FilesCompare), typeof(FilesCreateFolder),
        typeof(EditorEdit),
        typeof(GitStatus), typeof(GitStage), typeof(GitCommit), typeof(GitCompare), typeof(GitDiscard), typeof(GitSwitch),
        typeof(GitDeleteBranch), typeof(GitCreateBranch), typeof(GitShowCommits), typeof(GitShowBranches),
        typeof(GitPush), typeof(GitCancel),
        typeof(ProjectBuild), typeof(ProjectTest), typeof(ProjectRestore), typeof(ProjectRunProject),
        typeof(ProjectWatch),
        typeof(PackagesAdd), typeof(PackagesRemove), typeof(PackagesUpdate), typeof(PackagesFindPackage),
        typeof(SettingsSet), typeof(EnvironmentSet), typeof(UiSwitchMode),
        typeof(DocsHelp), typeof(DocsShowCommands),
        typeof(SystemShowUsage), typeof(SystemShowSystem), typeof(AppShowUpdates),
    ];
}

internal enum LayoutMode
{
    Tiled,
    HUD,
}

// ---- Core and Console ------------------------------------------------------------------

[Command("Navigate", Id = "core.navigate", Summary = "Changes Here.", Safety = Safety.ReadOnly)]
internal sealed class CoreNavigate : TestCommand
{
    [Argument(0, Summary = "The folder to go to"), MustExist] public FolderPath? Target { get; init; }
    [Keyword("Up", Summary = "Go to the parent folder")] public bool Up { get; init; }
    [Keyword("Back", Summary = "Go to the previous folder")] public bool Back { get; init; }
    [Keyword("Home", Summary = "Go to the home folder")] public bool Home { get; init; }
}

[Command("Find", Kind = "program", Id = "core.find-program", Summary = "Shows where a program on PATH comes from.")]
internal sealed class CoreFindProgram : TestCommand
{
    [Argument(0, Summary = "The program")] public required ProgramRef Program { get; init; }
}

[Command("Run", Kind = "program", KindOptional = true, Id = "core.run-program", Summary = "Runs a program, captured.",
         Safety = Safety.Modifies, Reversible = Reversible.Never)]
internal sealed class CoreRunProgram : TestCommand
{
    [Argument(0, Summary = "A program word or an executable path")] public required ProgramRef Program { get; init; }
    [RawTail(Summary = "The program's arguments, split by the Windows argv rules")] public IReadOnlyList<string> Arguments { get; init; } = [];
    [Option(Summary = "Run in a separate window")] public bool InSeparateWindow { get; init; }
}

[Command("Watch", Id = "core.watch", Summary = "Runs a command again whenever files change.")]
internal sealed class CoreWatch : TestCommand
{
    [Argument(0, Summary = "The command line to run again")] public required CommandLine Command { get; init; }
}

[Command("Undo", Id = "core.undo", Summary = "Reverses a journaled operation.", Safety = Safety.Modifies)]
internal sealed class CoreUndo : TestCommand
{
    [Argument(0, Summary = "The block to undo; the last undoable one by default")] public BlockRef? Target { get; init; }
}

[Command("Show", Kind = "history", Id = "core.show-history", Summary = "Shows the command history.")]
internal sealed class CoreShowHistory : TestCommand
{
}

[Command("Run", Id = "console.run", Summary = "Runs a block again with its frozen binding.", Safety = Safety.Modifies)]
internal sealed class ConsoleRun : TestCommand
{
    [Argument(0, Summary = "The block to run again")] public required BlockRef Block { get; init; }
}

[Command("Watch", Id = "console.watch", Summary = "Keeps a block live.")]
internal sealed class ConsoleWatch : TestCommand
{
    [Argument(0, Summary = "The block to keep live")] public required BlockRef Block { get; init; }
}

[Command("Copy", Id = "console.copy", Summary = "Copies a block to the clipboard.")]
internal sealed class ConsoleCopy : TestCommand
{
    [Argument(0, Summary = "The block to copy")] public required BlockRef Block { get; init; }
}

[Command("Compare", Id = "console.compare", Summary = "Shows the differences between two runs.")]
internal sealed class ConsoleCompare : TestCommand
{
    [Argument(0, Summary = "The first run")] public required BlockRef Left { get; init; }
    [Argument(1, Summary = "The second run")] public required BlockRef Right { get; init; }
}

[Command("Clear", Id = "console.clear", Summary = "Hides the Console's blocks.")]
internal sealed class ConsoleClear : TestCommand
{
}

[Command("Close", Id = "console.close", Summary = "Closes the Console.")]
internal sealed class ConsoleClose : TestCommand
{
}

// ---- Files and Editor ---------------------------------------------------------------------

[Command("List", Id = "files.list", Summary = "Lists a folder's contents.")]
internal sealed class FilesList : TestCommand
{
    [Argument(0, Summary = "The folder; Here by default"), MustExist] public FolderPath? Folder { get; init; }
    [Option(Summary = "Show subfolders as a tree")] public bool Tree { get; init; }
    [Option(Summary = "Include hidden files")] public bool IncludeHidden { get; init; }
}

[Command("View", Id = "files.view", Summary = "Shows a file's content.")]
internal sealed class FilesView : TestCommand
{
    [Argument(0, Summary = "The file"), MustExist] public required FilePath File { get; init; }
}

[Command("Find", Id = "files.find", Summary = "Finds files and folders by name.")]
internal sealed class FilesFind : TestCommand
{
    [Argument(0, Summary = "A name or a pattern")] public required PathPattern Pattern { get; init; }
}

[Command("Find", Id = "files.find-text", Summary = "Finds text in files.")]
internal sealed class FilesFindText : TestCommand
{
    [Argument(0, Summary = "The text to find")] public required SearchText Text { get; init; }
    [Role(Role.Position, Summary = "The folder to search; Here by default"), MustExist] public FolderPath? Folder { get; init; }
    [Option(Summary = "Only files whose names match")] public PathPattern? Matching { get; init; }
    [Option(Summary = "Treat the text as a regular expression")] public bool Regex { get; init; }
    [Option(Summary = "Match case")] public bool CaseSensitive { get; init; }
}

[Command("Copy", Id = "files.copy", Summary = "Copies files and folders.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class FilesCopy : TestCommand
{
    [Argument(0, Summary = "Files and folders to copy"), MustExist] public required IReadOnlyList<FileOrFolder> Targets { get; init; }
    [Argument(1), Role(Role.Goal, Summary = "Where to put the copy")] public required FolderPath Destination { get; init; }
    [Option(Summary = "Replace files that already exist")] public bool Overwrite { get; init; }
}

[Command("Delete", Id = "files.delete", Summary = "Moves files and folders to the Recycle Bin.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class FilesDelete : TestCommand
{
    [Argument(0, Summary = "Files and folders to delete"), MustExist] public required IReadOnlyList<FileOrFolder> Targets { get; init; }
    [Option(Summary = "Delete permanently instead of using the Recycle Bin", Safety = Safety.Destructive)] public bool Permanently { get; init; }
}

[Command("Open", Id = "files.open", Summary = "Opens a file or folder in its default app.")]
internal sealed class FilesOpen : TestCommand
{
    [Argument(0, Summary = "The file or folder"), MustExist] public required FileOrFolder Target { get; init; }
}

[Command("Compare", Id = "files.compare", Summary = "Shows the differences between two files.")]
internal sealed class FilesCompare : TestCommand
{
    [Argument(0, Summary = "The first file"), MustExist] public required FilePath Left { get; init; }
    [Argument(1, Summary = "The second file"), MustExist] public required FilePath Right { get; init; }
}

[Command("Create", Kind = "folder", Id = "files.create-folder", Summary = "Creates a folder.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class FilesCreateFolder : TestCommand
{
    [Argument(0, Summary = "The new folder")] public required FolderPath Name { get; init; }
}

[Command("Edit", Id = "editor.edit", Summary = "Opens a file in the Editor.")]
internal sealed class EditorEdit : TestCommand
{
    [Argument(0, Summary = "The file")] public required FilePath File { get; init; }
}

// ---- Git -------------------------------------------------------------------------------------

[Command("Status", Id = "git.status", Summary = "Shows the repository's branch and changed files.")]
internal sealed class GitStatus : TestCommand
{
}

[Command("Stage", Id = "git.stage", Summary = "Marks changes for the next commit.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class GitStage : TestCommand
{
    [Argument(0, Summary = "Paths, or a location to stage one change")] public required IReadOnlyList<FileLocation> Targets { get; init; }
}

[Command("Commit", Id = "git.commit", Summary = "Records the staged changes.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class GitCommit : TestCommand
{
    [Argument(0, Summary = "The commit message; the Editor opens without one")] public Text? Message { get; init; }
}

[Command("Compare", Id = "git.compare", Summary = "Shows the working changes, or one file against the last commit.")]
internal sealed class GitCompare : TestCommand
{
    [Argument(0, Summary = "A file to compare with the last commit")] public FilePath? Path { get; init; }
}

[Command("Discard", Id = "git.discard", Summary = "Throws away uncommitted changes to files.", Safety = Safety.Destructive, Reversible = Reversible.Never)]
internal sealed class GitDiscard : TestCommand
{
    [Argument(0, Summary = "The files whose changes to throw away")] public IReadOnlyList<FileOrFolder>? Targets { get; init; }
    [Keyword("All", Summary = "Throw away every uncommitted change")] public bool All { get; init; }
}

[Command("Switch", Id = "git.switch", Summary = "Switches to another branch.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class GitSwitch : TestCommand
{
    [Argument(0, Summary = "The branch")] public required Branch Branch { get; init; }
}

[Command("Delete", Kind = "branch", Id = "git.delete-branch", Summary = "Deletes a git branch.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class GitDeleteBranch : TestCommand
{
    [Argument(0, Summary = "The branch")] public required Branch Name { get; init; }
    [Option(Summary = "Delete even with unmerged commits")] public bool Force { get; init; } // classifier: Destructive
}

[Command("Create", Kind = "branch", Id = "git.create-branch", Summary = "Creates a git branch.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class GitCreateBranch : TestCommand
{
    [Argument(0, Summary = "The new branch")] public required Branch Name { get; init; }
    [Option(Summary = "Switch to the new branch")] public bool Switch { get; init; }
}

[Command("Show", Kind = "commits", Id = "git.show-commits", Summary = "Shows the commit log.")]
internal sealed class GitShowCommits : TestCommand
{
}

[Command("Show", Kind = "branches", Id = "git.show-branches", Summary = "Shows the branches.")]
internal sealed class GitShowBranches : TestCommand
{
}

[Command("Push", Id = "git.push", Summary = "Sends commits to the remote.", Safety = Safety.Modifies, Reversible = Reversible.Never)]
internal sealed class GitPush : TestCommand
{
    [Option(Summary = "Overwrite the remote branch")] public bool Force { get; init; } // classifier: Destructive
}

[Command("Cancel", Id = "git.cancel", Summary = "Cancels a merge, rebase or cherry-pick in progress.", Safety = Safety.Modifies)]
internal sealed class GitCancel : TestCommand
{
}

// ---- Project and packages (providers, D-049) ----------------------------------------------

[Command("Build", Id = "project.build", Summary = "Builds Here's project.", Safety = Safety.Modifies, Reversible = Reversible.Never)]
internal sealed class ProjectBuild : TestCommand
{
    [Argument(0, Summary = "The project; Here's by default"), MustExist] public ProjectPath? Project { get; init; }
    [Option(Summary = "The configuration; from the dotnet.defaultConfiguration setting by default")] public string? Configuration { get; init; }
}

[Command("Test", Id = "project.test", Summary = "Runs Here's tests.", Safety = Safety.Modifies, Reversible = Reversible.Never)]
internal sealed class ProjectTest : TestCommand
{
    [Argument(0, Summary = "The project; Here's by default"), MustExist] public ProjectPath? Project { get; init; }
    [Option(Summary = "Only tests whose names match")] public TestFilter? Matching { get; init; }
    [Keyword("Failed", Summary = "Run the tests that failed last time")] public bool Failed { get; init; }
    [Keyword("Changed", Summary = "Run the tests affected by changed files")] public bool Changed { get; init; }
}

[Command("Restore", Id = "project.restore", Summary = "Restores Here's project's packages.", Safety = Safety.Modifies, Reversible = Reversible.Never)]
internal sealed class ProjectRestore : TestCommand
{
    [Argument(0, Summary = "The project; Here's by default"), MustExist] public ProjectPath? Project { get; init; }
}

[Command("Run", Kind = "project", KindOptional = true, Id = "project.run-project", Summary = "Runs Here's project.",
         Safety = Safety.Modifies, Reversible = Reversible.Never)]
internal sealed class ProjectRunProject : TestCommand
{
    [Argument(0, Summary = "The project; Here's by default"), MustExist] public ProjectPath? Project { get; init; }
}

[Command("Watch", Id = "project.watch", Summary = "Runs Here's project and restarts it on change.", Safety = Safety.Modifies, Reversible = Reversible.Never)]
internal sealed class ProjectWatch : TestCommand
{
    [Argument(0, Summary = "The project; Here's by default"), MustExist] public ProjectPath? Project { get; init; }
}

[Command("Add", Id = "packages.add", Summary = "Adds a package to Here's project.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class PackagesAdd : TestCommand
{
    [Argument(0, Summary = "The package")] public required PackageId Package { get; init; }
}

[Command("Remove", Id = "packages.remove", Summary = "Removes a package from Here's project.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class PackagesRemove : TestCommand
{
    [Argument(0, Summary = "The package"), MustExist] public required PackageId Package { get; init; }
}

[Command("Update", Id = "packages.update", Summary = "Moves packages to newer versions.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class PackagesUpdate : TestCommand
{
    [Argument(0, Summary = "The package")] public PackageId? Package { get; init; }
    [Keyword("All", Summary = "Update every package")] public bool All { get; init; }
}

[Command("Find", Kind = "package", Id = "packages.find-package", Summary = "Searches for packages.")]
internal sealed class PackagesFindPackage : TestCommand
{
    [Argument(0, Summary = "What to search for")] public required Text Query { get; init; }
}

// ---- Settings, environment, UI ---------------------------------------------------------------

[Command("Set", Id = "settings.set", Summary = "Changes a setting.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class SettingsSet : TestCommand
{
    [Argument(0, Summary = "The setting")] public required SettingKey Key { get; init; }
    [Argument(1, Summary = "The new value")] public required Text Value { get; init; }
}

[Command("Set", Id = "environment.set", Summary = "Sets an environment variable for this session.", Safety = Safety.Modifies, Reversible = Reversible.WhenJournaled)]
internal sealed class EnvironmentSet : TestCommand
{
    [Argument(0, Summary = "NAME=value")] public required EnvAssignment Assignment { get; init; }
}

[Command("Switch", Kind = "mode", Id = "ui.switch-mode", Summary = "Switches between Tiled and HUD.")]
internal sealed class UiSwitchMode : TestCommand
{
    [Argument(0, Summary = "The mode")] public required Choice<LayoutMode> Mode { get; init; }
}

// ---- Docs, system, app -----------------------------------------------------------------------

[Command("Help", Id = "docs.help", Summary = "Shows help; with no argument, the welcome page.")]
internal sealed class DocsHelp : TestCommand
{
    [Argument(0, Summary = "The command")] public CommandRef? Command { get; init; }
}

[Command("Show", Kind = "commands", Id = "docs.show-commands", Summary = "Shows every command.")]
internal sealed class DocsShowCommands : TestCommand
{
}

[Command("Show", Kind = "usage", Id = "system.show-usage", Summary = "Shows live CPU, memory, disk and network use.")]
internal sealed class SystemShowUsage : TestCommand
{
}

[Command("Show", Kind = "system", Id = "system.show-system", Summary = "Shows the machine and the installed SDKs.")]
internal sealed class SystemShowSystem : TestCommand
{
}

[Command("Show", Kind = "updates", Id = "app.show-updates", Summary = "Shows what's new and checks for updates.")]
internal sealed class AppShowUpdates : TestCommand
{
}
