using System.ComponentModel;
using System.Diagnostics;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Platform.Windows;

/// <summary>Opens files and folders in their default apps (architecture §2.5; build plan 6.4): <c>ShellExecuteEx</c>
/// through <see cref="Process.Start(ProcessStartInfo)"/> with <see cref="ProcessStartInfo.UseShellExecute"/>. .NET runs it
/// on an STA thread when the caller's thread isn't one, so no COM code is needed. It never waits for the app.</summary>
/// <param name="explainer">Explains failures that aren't the shell's own; the Windows explainer by default.</param>
public sealed class WindowsShellOpen(IFileErrorExplainer? explainer = null) : IShellOpen
{
    private const int _fileNotFound = 2;
    private const int _pathNotFound = 3;
    private const int _accessDenied = 5;
    private const int _noAssociation = 1155;
    private const int _cancelled = 1223;

    /// <summary>The plain explanations for errors 2, 3 and 5: the shell's access denied is <c>files.access-denied</c>, not the
    /// Windows explainer's <c>files.read-only</c>, since opening doesn't write.</summary>
    private static readonly BasicFileErrorExplainer Plain = new();

    private readonly IFileErrorExplainer _explainer = explainer ?? new WindowsFileErrorExplainer();

    /// <inheritdoc/>
    public ValueTask OpenAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (cancellationToken.IsCancellationRequested)
        {
            return ValueTask.FromCanceled(cancellationToken);
        }

        try
        {
            var start = new ProcessStartInfo(path) { UseShellExecute = true };
            if (Path.GetDirectoryName(path) is { Length: > 0 } parent)
            {
                start.WorkingDirectory = parent;
            }

            // Null when the shell handed the file to an app that was already running (DDE): nothing to dispose.
            Process.Start(start)?.Dispose();
            return ValueTask.CompletedTask;
        }
        catch (Win32Exception e)
        {
            return ValueTask.FromException(Explain(e, path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return ValueTask.FromException(_explainer.Explain(e, path, FileVerb.Read));
        }
    }

    /// <summary>A shell failure in the words of §3.9.</summary>
    /// <param name="failure">What <c>ShellExecuteEx</c> reported.</param>
    /// <param name="path">The file or folder.</param>
    internal CommandException Explain(Win32Exception failure, string path)
    {
        string name = Path.GetFileName(path.TrimEnd('\\')) is { Length: > 0 } leaf ? leaf : path;
        return failure.NativeErrorCode switch
        {
            _noAssociation => new CommandException(
                Path.GetExtension(path) is { Length: > 1 } extension
                    ? $"No app is set to open {extension} files."
                    : $"No app is set to open {name}.",
                "files.no-app",
                $"To read it here: `View {Quoted(path)}`"),
            _cancelled => new CommandException($"Opening {name} was cancelled.", "files.open-cancelled"),
            // In the S2 explainer's words: files.not-found and files.access-denied.
            _fileNotFound or _pathNotFound => Plain.Explain(new FileNotFoundException(failure.Message, path, failure), path, FileVerb.Read),
            _accessDenied => Plain.Explain(new UnauthorizedAccessException(failure.Message, failure), path, FileVerb.Read),
            _ => _explainer.Explain(failure, path, FileVerb.Read),
        };
    }

    /// <summary>A path as a command line writes it: in double quotes when it has a space.</summary>
    private static string Quoted(string path) => path.Contains(' ', StringComparison.Ordinal) ? $"\"{path}\"" : path;
}
