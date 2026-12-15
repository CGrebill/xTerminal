using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Core;

/// <summary><c>Find program</c>: shows every file a program word would start, in search order; the first is the one
/// that runs (build plan 7.5). It never starts anything.</summary>
[Command("Find", Kind = "program", Id = "core.find-program", Summary = "Shows where a program on PATH comes from.", Safety = Safety.ReadOnly)]
[Example("Find program git", "Shows which git runs, and any other git on PATH.")]
[Example("Find program dotnet", "Shows which dotnet runs.")]
public sealed class FindProgram : ICommand
{
    /// <summary>The program word, or a path.</summary>
    [Argument(0, Summary = "The program to look for")]
    public required ProgramRef Program { get; init; }

    /// <inheritdoc/>
    public async ValueTask RunAsync(CommandContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        IReadOnlyList<string> matches = await context.Processes.FindProgramAsync(Program.Value, context.Session.Here, cancellationToken)
            .ConfigureAwait(false);
        if (matches.Count == 0)
        {
            throw new CommandException($"{Program.Value} isn't on PATH.", "core.program-not-found");
        }

        foreach (string path in matches)
        {
            if (await context.Files.GetAsync(path, cancellationToken).ConfigureAwait(false) is { } entry)
            {
                context.Out.Write(entry);
            }
        }

        string count = matches.Count == 1 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $" ({matches.Count} on PATH)");
        context.Out.Summary($"{Program.Value} runs {matches[0]}{count}");
    }
}
