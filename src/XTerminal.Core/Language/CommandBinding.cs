using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>The last step of §4.3: a candidate's binding becomes a <see cref="BoundCommand"/> with resolved values
/// (§4.10, D-089 item 2). Path values are resolved lexically against the frozen Here, with Windows rules on every OS.</summary>
internal static class CommandBinding
{
    /// <summary>Special words whose values only later slices can supply: items (S8) and known folders (S2).</summary>
    private static readonly HashSet<string> NotYetSupported = new(StringComparer.Ordinal) { "Last", "Selection", "Clipboard", "Desktop", "Downloads" };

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

        if (binding.Preview)
        {
            return Fail("NotYetSupported", "Preview arrives in a later build.");
        }

        string here = WindowsPath.Full(context.Here.Folder, ".");
        string home = WindowsPath.Full(context.Here.Home, ".");
        var resolved = new Binding(binding.Command);
        var diagnostics = new List<LanguageDiagnostic>();
        foreach ((ParameterDescriptor parameter, object value) in binding.Values)
        {
            resolved.Values[parameter] = value switch
            {
                bool or List<string> => value,
                List<object> list when IsResolvedPath(parameter) => list.Select(item => Resolve(parameter, item, here, home, diagnostics)).ToList(),
                _ when IsResolvedPath(parameter) => Resolve(parameter, value, here, home, diagnostics),
                _ => value,
            };
        }

        if (diagnostics.Count > 0)
        {
            return new BindResult(null, diagnostics);
        }

        var environment = new Dictionary<string, string>(context.Environment, StringComparer.OrdinalIgnoreCase);
        return new BindResult(
            new BoundCommand(binding.Command, candidate.Form, resolved.ToForm(), here, environment.AsReadOnly(), binding.Safety, resolved.Values),
            []);
    }

    /// <summary>Path values that name a file or folder: resolved to absolute paths. Patterns stay as written.</summary>
    private static bool IsResolvedPath(ParameterDescriptor parameter)
    {
        Type type = parameter.ValueType;
        return type == typeof(FilePath) || type == typeof(FolderPath) || type == typeof(FileOrFolder)
            || type == typeof(ProjectPath) || type == typeof(FileLocation);
    }

    /// <summary>Resolves one path value. <c>~</c> and <c>%NAME%</c> were translated while the tokens were bound, so the
    /// value is <c>Home\x</c> or the expanded text by now; a literal special word was stored as <c>.\Here</c>.</summary>
    private static object Resolve(ParameterDescriptor parameter, object value, string here, string home, List<LanguageDiagnostic> diagnostics)
    {
        string text = parameter.Values!.Format(value);
        string line = string.Empty;
        if (parameter.ValueType == typeof(FileLocation) && text.LastIndexOf(':') is int colon and > 1
            && colon < text.Length - 1 && text.AsSpan(colon + 1).IndexOfAnyExceptInRange('0', '9') < 0)
        {
            line = text[colon..];
            text = text[..colon];
        }

        int separator = text.AsSpan().IndexOfAny('\\', '/');
        string head = separator < 0 ? text : text[..separator];
        string rest = separator < 0 ? "." : text[(separator + 1)..];
        string? full = SpecialWords.Find(head) switch
        {
            "Here" => WindowsPath.Full(here, rest),
            "Home" => WindowsPath.Full(home, rest),
            { } special when NotYetSupported.Contains(special) => null,
            _ => WindowsPath.Full(here, text),
        };

        if (full is null)
        {
            diagnostics.Add(new LanguageDiagnostic("NotYetSupported", Severity.Error,
                $"{SpecialWords.Find(head)} arrives in a later build.", [], 0, 0));
            return value;
        }

        // Quoted, so the resolved text is taken literally: spaces and special characters survive the round trip.
        return parameter.Values.Parse(new ValueToken(full + line, Quoted: true)) ?? value;
    }

    private static BindResult Fail(string code, string message) =>
        new(null, [new LanguageDiagnostic(code, Severity.Error, message, [], 0, 0)]);
}
