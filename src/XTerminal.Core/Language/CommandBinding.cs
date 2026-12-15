using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>The last step of §4.3: a candidate's binding becomes a <see cref="BoundCommand"/> with resolved values
/// (§4.10, D-089 item 2). Path values are resolved lexically against the frozen Here, with Windows rules on every OS.</summary>
internal static class CommandBinding
{
    /// <summary>Special words whose values only a later slice can supply: items (S8).</summary>
    private static readonly HashSet<string> NotYetSupported = new(StringComparer.Ordinal) { "Last", "Selection", "Clipboard" };

    public static BindResult Bind(Candidate candidate, ParseContext context)
    {
        if (candidate.Binding is not { } binding)
        {
            return Fail("NotBindable", "This candidate didn't come from the language, so it can't be bound.");
        }

        if (!candidate.Runnable)
        {
            return Fail("NotRunnable", candidate.Missing.Count > 0
                ? $"The line isn't complete: {string.Join(", ", candidate.Missing)} is missing."
                : "The line can't run as written.");
        }

        string here = WindowsPath.Full(context.Here.Folder, ".");
        string home = WindowsPath.Full(context.Here.Home, ".");
        var resolved = new Binding(binding.Command);
        var diagnostics = new List<LanguageDiagnostic>();
        var folders = new Folders(here, home, context.Here.KnownFolders);
        foreach ((ParameterDescriptor parameter, object value) in binding.Values)
        {
            resolved.Values[parameter] = value switch
            {
                bool or List<string> => value,
                List<object> list when IsResolvedPath(parameter) => list.Select(item => Resolve(parameter, item, folders, diagnostics)).ToList(),
                _ when IsResolvedPath(parameter) => Resolve(parameter, value, folders, diagnostics),
                List<object> list when parameter.ValueType == typeof(PathPattern) => list.Select(item => ResolvePattern(parameter, item, folders, diagnostics)).ToList(),
                _ when parameter.ValueType == typeof(PathPattern) => ResolvePattern(parameter, value, folders, diagnostics),
                _ => value,
            };
        }

        if (diagnostics.Count > 0)
        {
            return new BindResult(null, diagnostics);
        }

        var environment = new Dictionary<string, string>(context.Environment, StringComparer.OrdinalIgnoreCase);
        return new BindResult(
            new BoundCommand(binding.Command, candidate.Form, resolved.ToForm(), here, environment.AsReadOnly(), binding.Safety, resolved.Values,
                binding.Preview),
            []);
    }

    /// <summary>Path values that name a file or folder: resolved to absolute paths. Patterns resolve only their folder
    /// part (<see cref="ResolvePattern"/>).</summary>
    private static bool IsResolvedPath(ParameterDescriptor parameter)
    {
        Type type = parameter.ValueType;
        return type == typeof(FilePath) || type == typeof(FolderPath) || type == typeof(FileOrFolder)
            || type == typeof(ProjectPath) || type == typeof(FileLocation);
    }

    /// <summary>Resolves one path value. <c>~</c> and <c>%NAME%</c> were translated while the tokens were bound, so the
    /// value is <c>Home\x</c> or the expanded text by now; a literal special word was stored as <c>.\Here</c>.</summary>
    private static object Resolve(ParameterDescriptor parameter, object value, Folders folders, List<LanguageDiagnostic> diagnostics)
    {
        string text = parameter.Values!.Format(value);
        string line = string.Empty;
        if (parameter.ValueType == typeof(FileLocation) && text.LastIndexOf(':') is int colon and > 1
            && colon < text.Length - 1 && text.AsSpan(colon + 1).IndexOfAnyExceptInRange('0', '9') < 0)
        {
            line = text[colon..];
            text = text[..colon];
        }

        if (ResolveText(text, folders, diagnostics) is not { } full)
        {
            return value;
        }

        // Quoted, so the resolved text is taken literally: spaces and special characters survive the round trip.
        return parameter.Values.Parse(new ValueToken(full + line, Quoted: true)) ?? value;
    }

    /// <summary>Resolves a pattern's folder part like a path and keeps its last part as typed (§4.2, build plan 6.3):
    /// <c>~\*.cs</c> binds <c>C:\Users\demo\*.cs</c>. A bare name or pattern (<c>*.cs</c>) stays bare.</summary>
    private static object ResolvePattern(ParameterDescriptor parameter, object value, Folders folders, List<LanguageDiagnostic> diagnostics)
    {
        string text = parameter.Values!.Format(value);
        int separator = text.LastIndexOfAny(['\\', '/']);
        if (separator < 0)
        {
            return value;
        }

        string folder = separator == 0 ? @"\" : text[..separator];
        string name = text[(separator + 1)..];
        if (ResolveText(folder, folders, diagnostics) is not { } full)
        {
            return value;
        }

        // Built directly: PathPattern declines quoted tokens, and the resolved path may hold spaces.
        return new PathPattern(full.TrimEnd('\\') + @"\" + name);
    }

    /// <summary>Resolves a path's text against Here, Home and the known folders; null (with a diagnostic) when its
    /// special word can't be resolved yet.</summary>
    private static string? ResolveText(string text, Folders folders, List<LanguageDiagnostic> diagnostics)
    {
        int separator = text.AsSpan().IndexOfAny('\\', '/');
        string head = separator < 0 ? text : text[..separator];
        string rest = separator < 0 ? "." : text[(separator + 1)..];
        string? special = SpecialWords.Find(head);
        string? full = special switch
        {
            "Here" => WindowsPath.Full(folders.Here, rest),
            "Home" => WindowsPath.Full(folders.Home, rest),
            "Desktop" or "Downloads" when folders.Known.TryGetValue(special, out string? known) => WindowsPath.Full(known, rest),
            "Desktop" or "Downloads" => null,
            not null when NotYetSupported.Contains(special) => null,
            _ => WindowsPath.Full(folders.Here, text),
        };

        if (full is null)
        {
            diagnostics.Add(new LanguageDiagnostic("NotYetSupported", Severity.Error,
                special is "Desktop" or "Downloads" ? $"{special} isn't available on this PC." : $"{special} arrives in a later build.", [], 0, 0));
        }

        return full;
    }

    private static BindResult Fail(string code, string message) =>
        new(null, [new LanguageDiagnostic(code, Severity.Error, message, [], 0, 0)]);

    /// <summary>The folders a path value can start from.</summary>
    private sealed record Folders(string Here, string Home, IReadOnlyDictionary<string, string> Known);
}
