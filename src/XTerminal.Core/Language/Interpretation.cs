using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>What Enter does with a line (architecture §4.3 Enter rule).</summary>
public enum EnterAction
{
    /// <summary>Enter runs the top candidate.</summary>
    Run,

    /// <summary>The top candidate is Destructive: Enter shows the inline confirmation with preview.</summary>
    Confirm,

    /// <summary>Enter opens the chooser with the choices.</summary>
    Chooser,

    /// <summary>A required argument is missing and nothing is proposed: Enter opens completion for it (§4.2).</summary>
    Complete,

    /// <summary>Nothing to do but read the diagnostics.</summary>
    None,

    /// <summary>A <c>?</c> line: the request goes to the AI harness, which fills the input (D-063).</summary>
    Ask,
}

/// <summary>Why the chooser opens.</summary>
public enum ChooserReason
{
    /// <summary>A keyword or kind word also names something that exists, or whose existence is unknown.</summary>
    Collision,

    /// <summary>Two readings of one command word both fit (the recorded <c>Run</c> tie).</summary>
    Tie,

    /// <summary>The command word has kind words only, and none was given.</summary>
    NoPlainReading,

    /// <summary>The head is a fuzzy correction; it never runs on its own.</summary>
    Fuzzy,

    /// <summary>Nothing runnable: candidates from the search index.</summary>
    SearchIndex,

    /// <summary>The line has shell operators; the chooser offers translations (AQ-78).</summary>
    ShellOperators,

    /// <summary>A teaching-only spelling: it explains and suggests, never runs.</summary>
    Teaching,
}

/// <summary>Where a candidate comes from, in precedence order (architecture §4.3).</summary>
public enum CandidateSource
{
    /// <summary>A command word, with kind word or plain readings.</summary>
    Command,

    /// <summary>The user's spellings.</summary>
    UserSpelling,

    /// <summary>Plugin and data-pack spellings.</summary>
    PluginSpelling,

    /// <summary>Built-in teaching and synonym packs.</summary>
    BuiltInSpelling,

    /// <summary>An existing path: its item's default action.</summary>
    ExistingPath,

    /// <summary>A program on PATH.</summary>
    Program,

    /// <summary>A fuzzy match.</summary>
    Fuzzy,

    /// <summary>The search index.</summary>
    SearchIndex,
}

/// <summary>A diagnostic attached to a span of the line.</summary>
/// <param name="Code">A stable code: MissingArgument, NotFound, WrongKind, InvalidArguments, KindHint, CrossWordHint,
/// ShellOperators, SingleQuotes, LiteralEnvSyntax, NoDescriptiveForm, FlagWithoutMeaning.</param>
/// <param name="Severity">The severity.</param>
/// <param name="Message">The message, in default words.</param>
/// <param name="Suggestions">Whole lines to offer instead, in default words.</param>
/// <param name="Start">The span's start in the line.</param>
/// <param name="Length">The span's length.</param>
public sealed record LanguageDiagnostic(string Code, Severity Severity, string Message, IReadOnlyList<string> Suggestions, int Start, int Length);

/// <summary>One way to read a line.</summary>
/// <param name="Source">Where it comes from.</param>
/// <param name="Form">The unbound id form (§4.10).</param>
/// <param name="Text">The explicit form in default words, e.g. <c>Run project app</c>.</param>
/// <param name="Safety">The effective safety, after options that raise it.</param>
/// <param name="Runnable">All required arguments bound and sync validation passed.</param>
/// <param name="Missing">Required parameters not bound, by property name.</param>
/// <param name="Spelling">The match text of the spelling row used, or null.</param>
/// <param name="Arrow"><c>typed → Canonical</c> in the user's words, or null.</param>
public sealed record Candidate(CandidateSource Source, CommandForm Form, string Text, Safety Safety, bool Runnable,
    IReadOnlyList<string> Missing, string? Spelling, string? Arrow)
{
    /// <summary>The resolver's binding: the typed values parsed from the tokens, quoting included. <see cref="ICommandLanguage.Bind"/>
    /// reuses it. Null for a candidate that didn't come from <see cref="ICommandLanguage.Interpret"/>.</summary>
    internal Binding? Binding { get; init; }
}

/// <summary>The result of interpreting one line (architecture §4.3, §4.8).</summary>
/// <param name="Enter">What Enter does.</param>
/// <param name="Top">The top candidate, also when it isn't runnable.</param>
/// <param name="RunnerUp">The best candidate from another source.</param>
/// <param name="ChooserReason">Why the chooser opens, when it does.</param>
/// <param name="Choices">The chooser's candidates, ranked, each in its explicit form.</param>
/// <param name="RememberOffered">Whether "Remember this choice" is offered (only for heads that aren't command words, C11).</param>
/// <param name="Diagnostics">Binding errors, hints, warnings and notes.</param>
/// <param name="Strip">The interpretation strip as text lines.</param>
/// <param name="ChooserFooter">The chooser's footer text, or null.</param>
/// <param name="AiRequest">For a <c>?</c> line, the text for the assistant.</param>
/// <param name="Teaching">A teaching-only row's explanation.</param>
public sealed record Interpretation(
    EnterAction Enter,
    Candidate? Top,
    Candidate? RunnerUp,
    ChooserReason? ChooserReason,
    IReadOnlyList<Candidate> Choices,
    bool RememberOffered,
    IReadOnlyList<LanguageDiagnostic> Diagnostics,
    IReadOnlyList<string> Strip,
    string? ChooserFooter,
    string? AiRequest,
    string? Teaching);

/// <summary>An unbound id form (architecture §4.10): the command's id and its values as written, keyed by C#
/// property name. Saved things store this, never words.</summary>
public sealed class CommandForm
{
    /// <summary>Creates a form.</summary>
    /// <param name="id">The command id.</param>
    /// <param name="args">Arguments: a string, or a list of strings for collection parameters.</param>
    /// <param name="options">Options: <c>true</c> for flags and keywords, a string for valued options.</param>
    public CommandForm(string id, IReadOnlyList<KeyValuePair<string, object>> args, IReadOnlyList<KeyValuePair<string, object>> options)
    {
        Id = id;
        Args = args;
        Options = options;
    }

    /// <summary>The command id.</summary>
    public string Id { get; }

    /// <summary>Arguments in declaration order: a string, or a list of strings.</summary>
    public IReadOnlyList<KeyValuePair<string, object>> Args { get; }

    /// <summary>Options in declaration order: <c>true</c>, or a string.</summary>
    public IReadOnlyList<KeyValuePair<string, object>> Options { get; }

    /// <summary>The value of an argument or option, or null.</summary>
    /// <param name="name">The property name.</param>
    public object? Get(string name) =>
        Args.Concat(Options).FirstOrDefault(pair => string.Equals(pair.Key, name, StringComparison.Ordinal)).Value;

    /// <summary>The JSON form: <c>{ "id": "files.delete", "args": { "Targets": ["bin"] }, "options": { } }</c>.</summary>
    public string ToJson()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            writer.WriteString("id", Id);
            Write(writer, "args", Args);
            Write(writer, "options", Options);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Reads the JSON form that <see cref="ToJson"/> writes. Values stay plain strings, lists of strings and
    /// booleans: nothing is parsed back into value types.</summary>
    /// <param name="json">The JSON form.</param>
    /// <exception cref="FormatException">The text isn't a form.</exception>
    public static CommandForm FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using var document = JsonDocument.Parse(json);
            return FromJson(document.RootElement);
        }
        catch (JsonException e)
        {
            throw new FormatException("The text isn't a command form.", e);
        }
    }

    /// <summary>Reads a form from a parsed JSON object (see <see cref="FromJson(string)"/>).</summary>
    /// <param name="element">The object.</param>
    /// <exception cref="FormatException">The object isn't a form.</exception>
    public static CommandForm FromJson(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty("id", out JsonElement id) || id.ValueKind != JsonValueKind.String)
        {
            throw new FormatException("A command form needs an id.");
        }

        return new CommandForm(id.GetString()!, Read(element, "args"), Read(element, "options"));
    }

    /// <inheritdoc/>
    public override string ToString() => ToJson();

    private static List<KeyValuePair<string, object>> Read(JsonElement form, string name)
    {
        var values = new List<KeyValuePair<string, object>>();
        if (!form.TryGetProperty(name, out JsonElement members))
        {
            return values;
        }

        if (members.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"A command form's {name} must be an object.");
        }

        foreach (JsonProperty member in members.EnumerateObject())
        {
            object value = member.Value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.String => member.Value.GetString()!,
                JsonValueKind.Array => member.Value.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String
                    ? item.GetString()!
                    : throw new FormatException($"{member.Name} holds a value that isn't text.")).ToArray(),
                _ => throw new FormatException($"{member.Name} holds a value that isn't text, a list or a flag."),
            };
            values.Add(new(member.Name, value));
        }

        return values;
    }

    /// <summary>A copy with one value of an argument replaced (for "did you mean" lines).</summary>
    internal CommandForm With(string name, string oldValue, string newValue)
    {
        object Replace(object value) => value switch
        {
            string text when text == oldValue => newValue,
            IReadOnlyList<string> list => list.Select(item => item == oldValue ? newValue : item).ToArray(),
            _ => value,
        };
        return new CommandForm(Id, [.. Args.Select(pair => pair.Key == name ? new KeyValuePair<string, object>(name, Replace(pair.Value)) : pair)], Options);
    }

    private static void Write(Utf8JsonWriter writer, string name, IReadOnlyList<KeyValuePair<string, object>> values)
    {
        writer.WriteStartObject(name);
        foreach ((string key, object value) in values)
        {
            switch (value)
            {
                case bool flag:
                    writer.WriteBoolean(key, flag);
                    break;
                case IReadOnlyList<string> list:
                    writer.WriteStartArray(key);
                    foreach (string item in list)
                    {
                        writer.WriteStringValue(item);
                    }

                    writer.WriteEndArray();
                    break;
                default:
                    writer.WriteString(key, value.ToString());
                    break;
            }
        }

        writer.WriteEndObject();
    }
}
