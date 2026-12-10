namespace XTerminal.Extensibility;

/// <summary>The class of tokens a value type accepts (architecture §4.2). Shapes keep the plain readings of
/// one command word apart (XT0103); they never decide between commands of different words.</summary>
public enum ValueShape
{
    /// <summary><c>#n</c>, <c>Name#n</c>, <c>#n-#m</c> only.</summary>
    BlockRef,

    /// <summary><c>NAME=value</c> with the <c>=</c> unquoted (D-079).</summary>
    Assignment,

    /// <summary><c>path:line</c>.</summary>
    Location,

    /// <summary>Path-like tokens, bare words, special words and (for patterns) <c>*</c> and <c>?</c>.</summary>
    Path,

    /// <summary>Digits.</summary>
    Number,

    /// <summary>Quoted tokens, and bare words where text is the only reading.</summary>
    Text,

    /// <summary>A command word plus the rest of the line.</summary>
    CommandLine,

    /// <summary>Bare words; dots allowed (and <c>/</c> for branches).</summary>
    Word,
}

/// <summary>One token offered to a value type's <c>Parse</c>.</summary>
/// <param name="Text">The token's text with its quotes removed (<c>""</c> inside quotes is one quote).</param>
/// <param name="Quoted">True when the value is literal text: a quote covered the whole token, or covered a special
/// character (<c>#</c>, <c>*</c>, <c>?</c>, <c>=</c>) that its special shape needs (<c>"#"12</c> is the text <c>#12</c>).
/// A token that is only partly quoted, and whose special characters are unquoted (<c>Set A="b c"</c>), is offered with
/// <c>Quoted</c> false. A quoted token is never a keyword or kind word (architecture §4.1, D-079).</param>
public readonly record struct ValueToken(string Text, bool Quoted);

/// <summary>A value type (architecture §3.3): decides which tokens it accepts and formats values back to
/// text. <c>Format</c> must round-trip through <c>Parse</c> in the invariant culture, because stored id
/// forms keep values as text (§4.10). Existence (does the folder or branch exist?) is not the value type's
/// business: the core checks it against its caches.</summary>
/// <typeparam name="TSelf">The value type itself.</typeparam>
public interface IValueType<TSelf>
    where TSelf : class, IValueType<TSelf>
{
    /// <summary>The name used in help, placeholders and errors, e.g. <c>Folder</c>.</summary>
    static abstract string Name { get; }

    /// <summary>The shape of the tokens this type accepts.</summary>
    static abstract ValueShape Shape { get; }

    /// <summary>Returns the value for a token, or null when the type doesn't accept it.</summary>
    /// <param name="token">The token.</param>
    static abstract TSelf? Parse(ValueToken token);

    /// <summary>The canonical, culture-invariant text of the value.</summary>
    string Format();
}

/// <summary>The special words of the language, resolved at bind time (architecture §4.1).</summary>
public static class SpecialWords
{
    /// <summary>Every special word in display casing.</summary>
    public static IReadOnlyList<string> All { get; } = ["Here", "Last", "Selection", "Clipboard", "Home", "Desktop", "Downloads"];

    /// <summary>Returns the display casing of a special word, or null when the text isn't one.</summary>
    /// <param name="text">The text to look up, in any casing.</param>
    public static string? Find(string text) =>
        All.FirstOrDefault(word => string.Equals(word, text, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Free text such as a commit message or a search query.</summary>
/// <param name="Value">The text.</param>
public sealed record Text(string Value) : IValueType<Text>
{
    /// <inheritdoc/>
    public static string Name => "Text";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Text;

    /// <inheritdoc/>
    public static Text? Parse(ValueToken token) => TokenShape.IsTextValue(token) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>Text to search for in file contents. Quoted tokens only, so <c>Find README</c> searches names and
/// <c>Find "README"</c> contents (architecture §4.2).</summary>
/// <param name="Value">The text.</param>
public sealed record SearchText(string Value) : IValueType<SearchText>
{
    /// <inheritdoc/>
    public static string Name => "Text";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Text;

    /// <inheritdoc/>
    public static SearchText? Parse(ValueToken token) => token.Quoted && token.Text.Length > 0 ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A number, digits with an optional fraction, in the invariant culture.</summary>
/// <param name="Value">The number as written.</param>
public sealed record Number(string Value) : IValueType<Number>
{
    /// <inheritdoc/>
    public static string Name => "Number";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Number;

    /// <inheritdoc/>
    public static Number? Parse(ValueToken token) => !token.Quoted && TokenShape.IsNumber(token.Text) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A path to a file, as written: relative to Here, absolute, or a special word.</summary>
/// <param name="Value">The path as written.</param>
public sealed record FilePath(string Value) : IValueType<FilePath>
{
    /// <inheritdoc/>
    public static string Name => "File";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Path;

    /// <inheritdoc/>
    public static FilePath? Parse(ValueToken token) => TokenShape.IsPathValue(token) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A path to a folder, as written: relative to Here, absolute, or a special word.</summary>
/// <param name="Value">The path as written.</param>
public sealed record FolderPath(string Value) : IValueType<FolderPath>
{
    /// <inheritdoc/>
    public static string Name => "Folder";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Path;

    /// <inheritdoc/>
    public static FolderPath? Parse(ValueToken token) => TokenShape.IsPathValue(token) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A path to a file or a folder, as written: relative to Here, absolute, or a special word.</summary>
/// <param name="Value">The path as written.</param>
public sealed record FileOrFolder(string Value) : IValueType<FileOrFolder>
{
    /// <inheritdoc/>
    public static string Name => "Path";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Path;

    /// <inheritdoc/>
    public static FileOrFolder? Parse(ValueToken token) => TokenShape.IsPathValue(token) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A name or a pattern with <c>*</c> and <c>?</c>. Declines quoted tokens (architecture §4.2).</summary>
/// <param name="Value">The pattern as written.</param>
public sealed record PathPattern(string Value) : IValueType<PathPattern>
{
    /// <inheritdoc/>
    public static string Name => "Pattern";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Path;

    /// <inheritdoc/>
    public static PathPattern? Parse(ValueToken token) => TokenShape.IsPatternValue(token) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A project: a folder holding one, or a project or solution file. Declines executable paths, which
/// are programs (architecture §4.2 <c>Run</c> readings).</summary>
/// <param name="Value">The path as written.</param>
public sealed record ProjectPath(string Value) : IValueType<ProjectPath>
{
    /// <inheritdoc/>
    public static string Name => "Project";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Path;

    /// <inheritdoc/>
    public static ProjectPath? Parse(ValueToken token) =>
        TokenShape.IsPathValue(token) && !TokenShape.HasExecutableExtension(token.Text) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A path, or a <c>path:line</c> location to point at one change (<c>Stage src\a.cs:3</c>).</summary>
/// <param name="Value">The path or location as written.</param>
public sealed record FileLocation(string Value) : IValueType<FileLocation>
{
    /// <inheritdoc/>
    public static string Name => "Location";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Location;

    /// <inheritdoc/>
    public static FileLocation? Parse(ValueToken token) =>
        TokenShape.IsPathValue(token) || (!token.Quoted && TokenShape.IsLocation(token.Text)) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A program: a word looked up on PATH (<c>npm</c>) or an executable path (<c>.\build.cmd</c>).</summary>
/// <param name="Value">The program as written.</param>
public sealed record ProgramRef(string Value) : IValueType<ProgramRef>
{
    /// <inheritdoc/>
    public static string Name => "Program";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Word;

    /// <inheritdoc/>
    public static ProgramRef? Parse(ValueToken token)
    {
        bool executablePath = (token.Quoted || TokenShape.IsPathLike(token.Text)) && TokenShape.HasExecutableExtension(token.Text);
        bool word = !token.Quoted && TokenShape.IsWordValue(token.Text, allowSlash: false);
        return executablePath || word ? new(token.Text) : null;
    }

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A git branch name. Accepts <c>/</c> (<c>feature/login</c>) and dots.</summary>
/// <param name="Value">The branch name.</param>
public sealed record Branch(string Value) : IValueType<Branch>
{
    /// <inheritdoc/>
    public static string Name => "Branch";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Word;

    /// <inheritdoc/>
    public static Branch? Parse(ValueToken token) => TokenShape.IsWordValue(token.Text, allowSlash: true) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A package id. Dots are allowed (<c>Microsoft.Extensions.Logging</c>).</summary>
/// <param name="Value">The package id.</param>
public sealed record PackageId(string Value) : IValueType<PackageId>
{
    /// <inheritdoc/>
    public static string Name => "Package";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Word;

    /// <inheritdoc/>
    public static PackageId? Parse(ValueToken token) => TokenShape.IsWordValue(token.Text, allowSlash: false) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A settings key. Dots are allowed (<c>dotnet.defaultConfiguration</c>).</summary>
/// <param name="Value">The key.</param>
public sealed record SettingKey(string Value) : IValueType<SettingKey>
{
    /// <inheritdoc/>
    public static string Name => "Setting";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Word;

    /// <inheritdoc/>
    public static SettingKey? Parse(ValueToken token) => TokenShape.IsWordValue(token.Text, allowSlash: false) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A test filter for <c>Test Matching</c>.</summary>
/// <param name="Value">The filter.</param>
public sealed record TestFilter(string Value) : IValueType<TestFilter>
{
    /// <inheritdoc/>
    public static string Name => "Filter";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Text;

    /// <inheritdoc/>
    public static TestFilter? Parse(ValueToken token) => TokenShape.IsTextValue(token) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>An environment assignment, <c>NAME=value</c>, written unquoted.</summary>
/// <param name="Value">The assignment as written.</param>
public sealed record EnvAssignment(string Value) : IValueType<EnvAssignment>
{
    /// <inheritdoc/>
    public static string Name => "Assignment";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Assignment;

    /// <inheritdoc/>
    public static EnvAssignment? Parse(ValueToken token) => !token.Quoted && TokenShape.IsAssignment(token.Text) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A block reference: <c>#12</c>, <c>Logs#12</c> or <c>#12-#15</c>. Never <c>Last</c> or <c>Selection</c>.</summary>
/// <param name="Value">The reference as written.</param>
public sealed record BlockRef(string Value) : IValueType<BlockRef>
{
    /// <inheritdoc/>
    public static string Name => "Block";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.BlockRef;

    /// <inheritdoc/>
    public static BlockRef? Parse(ValueToken token) => !token.Quoted && TokenShape.IsBlockRef(token.Text) ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A command, named by its command word and kind word in the user's words (<c>Help Delete branch</c>).
/// The core checks that the first token is a command word and gives this type the rest of the line.</summary>
/// <param name="Value">The command as written.</param>
public sealed record CommandRef(string Value) : IValueType<CommandRef>
{
    /// <inheritdoc/>
    public static string Name => "Command";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.CommandLine;

    /// <inheritdoc/>
    public static CommandRef? Parse(ValueToken token) => !token.Quoted && token.Text.Length > 0 ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>A whole command line (<c>Watch Test</c>). The core checks that the first token is a command word
/// and gives this type the rest of the line.</summary>
/// <param name="Value">The command line as written.</param>
public sealed record CommandLine(string Value) : IValueType<CommandLine>
{
    /// <inheritdoc/>
    public static string Name => "Command line";

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.CommandLine;

    /// <inheritdoc/>
    public static CommandLine? Parse(ValueToken token) => !token.Quoted && token.Text.Length > 0 ? new(token.Text) : null;

    /// <inheritdoc/>
    public string Format() => Value;
}

/// <summary>One of an enum's names, matched case-insensitively and formatted in the enum's casing.</summary>
/// <param name="Value">The chosen value.</param>
/// <typeparam name="TEnum">The enum.</typeparam>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "They implement IValueType's static abstract members.")]
public sealed record Choice<TEnum>(TEnum Value) : IValueType<Choice<TEnum>>
    where TEnum : struct, Enum
{
    /// <inheritdoc/>
    public static string Name => typeof(TEnum).Name;

    /// <inheritdoc/>
    public static ValueShape Shape => ValueShape.Word;

    /// <inheritdoc/>
    public static Choice<TEnum>? Parse(ValueToken token)
    {
        foreach (TEnum value in Enum.GetValues<TEnum>())
        {
            if (string.Equals(value.ToString(), token.Text, StringComparison.OrdinalIgnoreCase))
            {
                return new(value);
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public string Format() => Value.ToString();
}

/// <summary>Token shape tests shared by the built-in value types (architecture §4.1 token rules).</summary>
internal static class TokenShape
{
    private static readonly string[] ExecutableExtensions = [".exe", ".cmd", ".bat", ".ps1", ".com"];

    /// <summary>Contains <c>\ / :</c> or starts with <c>.</c> or <c>~</c>. A dot inside a word never makes it path-like.</summary>
    public static bool IsPathLike(string text) =>
        text.AsSpan().IndexOfAny('\\', '/', ':') >= 0 || text.StartsWith('.') || text.StartsWith('~');

    public static bool IsPattern(string text) => text.AsSpan().IndexOfAny('*', '?') >= 0;

    public static bool HasExecutableExtension(string text) =>
        ExecutableExtensions.Any(extension => text.EndsWith(extension, StringComparison.OrdinalIgnoreCase));

    public static bool IsNumber(string text)
    {
        int dot = text.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? IsDigits(text) : IsDigits(text.AsSpan(0, dot)) && IsDigits(text.AsSpan(dot + 1));
    }

    public static bool IsBlockRef(string text)
    {
        int hash = text.IndexOf('#', StringComparison.Ordinal);
        if (hash < 0 || (hash > 0 && !char.IsAsciiLetter(text[0])))
        {
            return false;
        }

        for (int i = 0; i < hash; i++)
        {
            if (!char.IsAsciiLetterOrDigit(text[i]))
            {
                return false;
            }
        }

        ReadOnlySpan<char> rest = text.AsSpan(hash + 1);
        int range = rest.IndexOf("-#", StringComparison.Ordinal);
        return range < 0 ? IsDigits(rest) : IsDigits(rest[..range]) && IsDigits(rest[(range + 2)..]);
    }

    public static bool IsAssignment(string text)
    {
        int equals = text.IndexOf('=', StringComparison.Ordinal);
        if (equals < 1 || !(char.IsAsciiLetter(text[0]) || text[0] == '_'))
        {
            return false;
        }

        for (int i = 1; i < equals; i++)
        {
            if (!(char.IsAsciiLetterOrDigit(text[i]) || text[i] == '_'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary><c>path:line</c>, never a bare drive (<c>C:</c>).</summary>
    public static bool IsLocation(string text)
    {
        int colon = text.LastIndexOf(':');
        return colon > 1 && IsDigits(text.AsSpan(colon + 1));
    }

    public static bool IsUrl(string text) => text.Contains("://", StringComparison.Ordinal);

    /// <summary>Path shape: quoted text, or a bare token that isn't a block reference, assignment, location,
    /// URL or pattern.</summary>
    public static bool IsPathValue(ValueToken token) =>
        token.Text.Length > 0 && (token.Quoted || !(IsBlockRef(token.Text) || IsAssignment(token.Text)
            || IsLocation(token.Text) || IsUrl(token.Text) || IsPattern(token.Text)));

    /// <summary>A name or pattern: bare only.</summary>
    public static bool IsPatternValue(ValueToken token) =>
        !token.Quoted && token.Text.Length > 0
        && !(IsBlockRef(token.Text) || IsAssignment(token.Text) || IsLocation(token.Text) || IsUrl(token.Text));

    /// <summary>Text shape: quoted text, or a bare token that isn't a block reference or assignment.</summary>
    public static bool IsTextValue(ValueToken token) =>
        token.Quoted || (token.Text.Length > 0 && !IsBlockRef(token.Text) && !IsAssignment(token.Text));

    /// <summary>Word shape: no spaces or path characters; dots allowed; <c>/</c> only when allowed.</summary>
    public static bool IsWordValue(string text, bool allowSlash)
    {
        if (text.Length == 0 || text[0] is '.' or '~' or '-' || IsBlockRef(text) || IsAssignment(text))
        {
            return false;
        }

        foreach (char c in text)
        {
            if (char.IsWhiteSpace(c) || c is '\\' or ':' or '*' or '?' or '"' or '=' || (c == '/' && !allowSlash))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsDigits(ReadOnlySpan<char> text) => text.Length > 0 && text.IndexOfAnyExceptInRange('0', '9') < 0;
}
