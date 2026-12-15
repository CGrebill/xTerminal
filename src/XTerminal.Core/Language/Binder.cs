using System.Globalization;
using System.Text;
using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>A sync validation problem on one bound value (architecture §3.3 Validation).</summary>
internal sealed record Problem(ParameterDescriptor Parameter, string Value, string Code, string Message);

/// <summary>One command bound to some tokens (architecture §4.2 binding order).</summary>
internal sealed class Binding(CommandDescriptor command)
{
    public CommandDescriptor Command { get; } = command;

    /// <summary>Bound values: a parsed value, a <c>List&lt;object&gt;</c> for collections, <c>true</c> for flags and
    /// keywords, a <c>List&lt;string&gt;</c> for the raw tail.</summary>
    public Dictionary<ParameterDescriptor, object> Values { get; } = [];

    /// <summary>The index of the token each value came from, when it came from one.</summary>
    public Dictionary<ParameterDescriptor, int> ValueTokens { get; } = [];

    /// <summary>Indices of tokens read as keywords (candidates for a keyword collision).</summary>
    public List<int> KeywordTokens { get; } = [];

    /// <summary>Indices of unquoted special words bound as path values (candidates for a special-word collision).</summary>
    public List<int> SpecialTokens { get; } = [];

    /// <summary>The parameter and formatted value each value token was bound to.</summary>
    public Dictionary<int, (ParameterDescriptor Parameter, string Value)> TokenValues { get; } = [];

    public bool Preview { get; set; }

    /// <summary>Why the tokens don't fit this command, or null when they do.</summary>
    public string? Error { get; set; }

    public bool UsedCommandLine { get; set; }

    public List<ParameterDescriptor> Missing { get; } = [];

    public List<Problem> Problems { get; } = [];

    public List<LanguageDiagnostic> Notes { get; } = [];

    public bool Valid => Error is null;

    public bool Runnable => Valid && Missing.Count == 0 && Problems.Count == 0;

    /// <summary>The effective safety: options may only raise the declared level (§3.4).</summary>
    public Safety Safety => Values.Keys.Where(p => p.IsOption).Select(p => p.RaisesTo).Append(Command.Safety).Max();

    /// <summary>The bound value of a parameter as text (the first item for collections), or null.</summary>
    public string? Text(ParameterDescriptor parameter) => Texts(parameter) is { Count: > 0 } texts ? texts[0] : null;

    public IReadOnlyList<string> Texts(ParameterDescriptor parameter) => Values.GetValueOrDefault(parameter) switch
    {
        null or bool => [],
        List<string> raw => raw,
        List<object> list => [.. list.Select(item => parameter.Values!.Format(item))],
        object value => [parameter.Values!.Format(value)],
    };

    public CommandForm ToForm()
    {
        var args = new List<KeyValuePair<string, object>>();
        var options = new List<KeyValuePair<string, object>>();
        foreach (ParameterDescriptor parameter in Command.Parameters)
        {
            if (!Values.TryGetValue(parameter, out object? value))
            {
                continue;
            }

            if (parameter.IsOptionLike)
            {
                options.Add(new(parameter.Name, value is bool ? true : Text(parameter)!));
            }
            else if (parameter.IsList || parameter.IsRawTail)
            {
                args.Add(new(parameter.Name, Texts(parameter)));
            }
            else
            {
                args.Add(new(parameter.Name, Text(parameter)!));
            }
        }

        if (Preview)
        {
            options.Add(new("Preview", true));
        }

        return new CommandForm(Command.Id, args, options);
    }
}

/// <summary>Binds tokens to one command (architecture §4.2): role-marked values, then option words and keywords,
/// then positional values in order, by type. It reads only the caches, so it stays synchronous.</summary>
internal sealed class Binder(VocabularySnapshot vocabulary, HereSnapshot here, IReadOnlyDictionary<string, string> environment)
{
    private static readonly string[] ProjectExtensions = [".csproj", ".fsproj", ".vbproj", ".proj", ".sln", ".slnx"];

    public Binding Bind(CommandDescriptor command, IReadOnlyList<Token> tokens, Line line,
        IReadOnlyDictionary<ParameterDescriptor, object>? seed = null, int forcedValue = -1)
    {
        var binding = new Binding(command);
        foreach ((ParameterDescriptor parameter, object value) in seed ?? new Dictionary<ParameterDescriptor, object>())
        {
            binding.Values[parameter] = value;
        }

        if (command.Parameters.FirstOrDefault(p => p.IsRawTail) is { } rawTail)
        {
            BindProgram(binding, rawTail, tokens, line);
        }
        else
        {
            Fill(binding, tokens, line, forcedValue);
        }

        if (binding.Valid)
        {
            binding.Missing.AddRange(command.Parameters.Where(p => p.IsRequired && !binding.Values.ContainsKey(p)));
            Validate(binding);
        }

        return binding;
    }

    /// <summary>A program reading with a fixed program and arguments (the <c>cmd /d /c</c> candidate).</summary>
    public static Binding BindProgram(CommandDescriptor command, string program, IReadOnlyList<string> arguments)
    {
        var binding = new Binding(command);
        ParameterDescriptor programParameter = command.Parameters.First(p => p.Position == 0);
        binding.Values[programParameter] = programParameter.Values!.Parse(new ValueToken(program, false))!;
        binding.Values[command.Parameters.First(p => p.IsRawTail)] = arguments.ToList();
        return binding;
    }

    /// <summary>Whether a bound value names something that exists (§4.2 Existence). Values without a cache
    /// (text, block references) never collide.</summary>
    public Existence Exists(ParameterDescriptor parameter, string value)
    {
        Type type = parameter.ValueType;
        if (TakesSpecialWords(parameter) && SpecialWords.Find(value) is not null)
        {
            return Existence.No;
        }

        if (type == typeof(ProjectPath))
        {
            if (Locate(value) is not { } path)
            {
                return Existence.Unknown;
            }

            return here.Paths.Probe(path) switch
            {
                PathKind.Folder => here.Paths.HoldsProject(path) ? Existence.Yes : Existence.No,
                PathKind.File => IsProjectFile(value) ? Existence.Yes : Existence.No,
                PathKind.Unknown => Existence.Unknown,
                _ => Existence.No,
            };
        }

        if (type == typeof(FilePath) || type == typeof(FolderPath) || type == typeof(FileOrFolder) || type == typeof(FileLocation))
        {
            if (Locate(StripLine(value)) is not { } path)
            {
                return Existence.Unknown;
            }

            return here.Paths.Probe(path) switch
            {
                PathKind.File or PathKind.Folder => Existence.Yes,
                PathKind.Unknown => Existence.Unknown,
                _ => Existence.No,
            };
        }

        return type == typeof(Branch) ? here.Git.BranchExists(value)
            : type == typeof(PackageId) ? here.Packages.IsReferenced(value)
            : type == typeof(ProgramRef) ? here.Programs.IsOnPath(value)
            : Existence.No;
    }

    /// <summary>The combined existence of a binding's argument values: No if any is missing, Unknown if any is
    /// unknown, else Yes. Arguments without a cache count as Yes.</summary>
    public Existence ExistenceOf(Binding binding)
    {
        Existence result = Existence.Yes;
        foreach (ParameterDescriptor parameter in binding.Values.Keys.Where(p => !p.IsOptionLike && !p.IsRawTail && HasCache(p.ValueType)))
        {
            foreach (string value in binding.Texts(parameter))
            {
                Existence existence = Exists(parameter, value);
                if (existence == Existence.No)
                {
                    return Existence.No;
                }

                if (existence == Existence.Unknown)
                {
                    result = Existence.Unknown;
                }
            }
        }

        return result;
    }

    internal static bool IsProjectFile(string path) =>
        ProjectExtensions.Any(extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase));

    private static bool HasCache(Type type) =>
        type == typeof(ProjectPath) || type == typeof(FilePath) || type == typeof(FolderPath) || type == typeof(FileOrFolder)
        || type == typeof(Branch) || type == typeof(PackageId) || type == typeof(ProgramRef);

    private static string StripLine(string value) =>
        value.LastIndexOf(':') is int colon and > 1 && colon < value.Length - 1 && value.AsSpan(colon + 1).IndexOfAnyExceptInRange('0', '9') < 0
            ? value[..colon]
            : value;

    /// <summary>True for parameters whose values may be special words (<c>Here</c>, <c>Last</c>, <c>Home</c>): paths and locations.</summary>
    internal static bool TakesSpecialWords(ParameterDescriptor parameter) => parameter.Values?.Shape is ValueShape.Path or ValueShape.Location;

    /// <summary>Offers a token to the parameter's value type after the binder's input translations (§3.3, §4.1, §4.10,
    /// AQ-61, D-078, D-079). In path values: <c>~</c>, <c>~\src</c> and <c>~/src</c> are <c>Home</c> and <c>Home\src</c>,
    /// whether the <c>~</c> is quoted or not (<c>"~\My Docs"</c>, <c>~"\My Docs"</c>); the separator after <c>~</c> becomes
    /// <c>\</c> and the rest is kept as typed. In unquoted path values <c>%NAME%</c> expands from the session's environment.
    /// In a token that a quote took part in, nothing else is translated: <c>%NAME%</c> stays as written, and a special
    /// word, or a path that starts with one, is a relative path (<c>"Last"</c> → <c>.\Last</c>), so the stored form
    /// round-trips. The literal side of a collision reads a <c>~</c> as a folder of that name (<c>.\~\src</c>). A partly
    /// quoted token whose special shape needs a quoted character is offered as quoted (<see cref="Token.Value"/>).</summary>
    internal object? Parse(ParameterDescriptor parameter, Token token)
    {
        // Decided on the token as typed, before the text is rewritten: the mask is aligned with the typed text.
        ValueToken value = token.Value;
        if (TakesSpecialWords(parameter))
        {
            string text = token.Text;
            if (token.IsHome)
            {
                string rest = text.Length > 2 ? text[2..] : string.Empty;
                text = text.Length == 1 ? "Home" : @"Home\" + (token.Literal ? rest : Expand(rest));
            }
            else if (token.Literal)
            {
                text = StartsWithSpecialWord(text) || Token.IsHomeText(text) ? @".\" + text : text;
            }
            else
            {
                text = Expand(text);
            }

            value = value with { Text = text };
        }

        return parameter.Values!.Parse(value);
    }

    /// <summary>What the caches probe for a path value: <c>Home\src</c> and <c>Here\src</c> resolve against those folders
    /// (D-078). Null for a path under another special word, whose folder only the run knows; other paths go as written.</summary>
    internal string? Locate(string value)
    {
        int separator = value.AsSpan().IndexOfAny('\\', '/');
        string? special = SpecialWords.Find(separator < 0 ? value : value[..separator]);
        return special switch
        {
            null => value,
            "Home" => WindowsPath.Full(here.Home, separator < 0 ? "." : value[(separator + 1)..]),
            "Here" => WindowsPath.Full(here.Folder, separator < 0 ? "." : value[(separator + 1)..]),
            _ => null,
        };
    }

    private static bool StartsWithSpecialWord(string text)
    {
        int separator = text.AsSpan().IndexOfAny('\\', '/');
        return SpecialWords.Find(separator < 0 ? text : text[..separator]) is not null;
    }

    /// <summary>Expands <c>%NAME%</c> from the session's environment, as cmd does. An unknown name stays as written.</summary>
    private string Expand(string text)
    {
        if (!text.Contains('%', StringComparison.Ordinal))
        {
            return text;
        }

        var builder = new StringBuilder();
        int i = 0;
        while (i < text.Length)
        {
            int open = text.IndexOf('%', i);
            int close = open < 0 ? -1 : text.IndexOf('%', open + 1);
            if (close < 0)
            {
                builder.Append(text, i, text.Length - i);
                break;
            }

            if (Variable(text[(open + 1)..close]) is { } value)
            {
                builder.Append(text, i, open - i).Append(value);
                i = close + 1;
            }
            else
            {
                // Not a variable: keep the text, and let the second % open the next name.
                builder.Append(text, i, close - i);
                i = close;
            }
        }

        return builder.ToString();
    }

    private string? Variable(string name) =>
        name.Length == 0 ? null
        : environment.TryGetValue(name, out string? value) ? value
        : environment.FirstOrDefault(pair => string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase)).Value;

    private static bool Set(Binding binding, ParameterDescriptor parameter, object value, int tokenIndex)
    {
        if (binding.Values.ContainsKey(parameter))
        {
            binding.Error = $"{parameter.Name} is given twice.";
            return false;
        }

        binding.Values[parameter] = parameter.IsList ? new List<object> { value } : value;
        binding.ValueTokens[parameter] = tokenIndex;
        Record(binding, parameter, value, tokenIndex);
        return true;
    }

    private static void Record(Binding binding, ParameterDescriptor parameter, object value, int tokenIndex)
    {
        string text = parameter.Values!.Format(value);
        binding.TokenValues[tokenIndex] = (parameter, text);
        // Home\src as well as Home: the literal reading .\Home\src (or .\~\src for ~\src) may exist too (§4.3 collision,
        // D-078). A quoted ~ path joins in like an unquoted one (D-079); a literal special word is stored as .\Home\src.
        if (TakesSpecialWords(parameter) && StartsWithSpecialWord(text))
        {
            binding.SpecialTokens.Add(tokenIndex);
        }
    }

    /// <summary><c>Run &lt;program&gt; args…</c>: the first token is the program, the rest of the line is raw text split
    /// by the Windows argv rules (§4.1).</summary>
    private void BindProgram(Binding binding, ParameterDescriptor rawTail, IReadOnlyList<Token> tokens, Line line)
    {
        ParameterDescriptor program = binding.Command.Parameters.First(p => p.Position == 0);
        if (tokens.Count == 0 || binding.Values.ContainsKey(program))
        {
            return;
        }

        Token first = tokens[0];
        if (Parse(program, first) is not { } value)
        {
            binding.Error = $"'{first.Text}' isn't a program.";
            return;
        }

        binding.Values[program] = value;
        binding.ValueTokens[program] = 0;
        int last = tokens.Count - 1;
        if (last > 0 && !tokens[last].Literal && vocabulary.FindOption(binding.Command, tokens[last].Text) is { IsFlag: true } flag)
        {
            binding.Values[flag] = true;
            last--;
        }

        string tail = last > 0 ? line.Text[first.End..tokens[last].End] : string.Empty;
        List<string> arguments = Argv.Split(tail, Variable);
        if (arguments.Count > 0)
        {
            binding.Values[rawTail] = arguments;
        }

        if (tail.Contains('\'', StringComparison.Ordinal))
        {
            binding.Notes.Add(new LanguageDiagnostic("SingleQuotes", Severity.Warning,
                "Single quotes aren't quotes on Windows: the program gets them as part of the argument.", [], first.End, tail.Length));
        }

        foreach (string argument in arguments.Where(a => a.Contains("$env:", StringComparison.OrdinalIgnoreCase) || a.StartsWith('~')))
        {
            binding.Notes.Add(new LanguageDiagnostic("LiteralEnvSyntax", Severity.Warning,
                $"'{argument}' is passed literally: programs don't expand it. %NAME% is expanded.", [], first.End, tail.Length));
        }
    }

    private void Fill(Binding binding, IReadOnlyList<Token> tokens, Line line, int forcedValue)
    {
        CommandDescriptor command = binding.Command;
        List<ParameterDescriptor> positional = [.. command.Parameters.Where(p => p.Position is not null).OrderBy(p => p.Position)];

        // A CommandLine argument takes a command word and the rest of the line (Watch Test, Help Delete branch).
        if (positional.Count > 0 && positional[0].Values?.Shape == ValueShape.CommandLine && !binding.Values.ContainsKey(positional[0]))
        {
            if (tokens.Count > 0)
            {
                Token first = tokens[0];
                if (first.Literal || vocabulary.FindCommandWord(first.Text) is null)
                {
                    binding.Error = $"'{first.Text}' isn't a command.";
                    return;
                }

                binding.Values[positional[0]] = positional[0].Values!.Parse(new ValueToken(line.Slice(first, tokens[^1]), false))!;
                binding.ValueTokens[positional[0]] = 0;
                binding.UsedCommandLine = true;
            }

            return;
        }

        var values = new List<(Token Token, int Index)>();
        for (int i = 0; i < tokens.Count; i++)
        {
            Token token = tokens[i];
            // A quoted "~" is still Home (D-079), so it reaches the Home keyword like an unquoted ~.
            if ((token.Literal && !token.IsTilde) || i == forcedValue)
            {
                values.Add((i == forcedValue ? token.AsLiteral() : token, i));
                continue;
            }

            // 1. Role-marked values: To C:\x, ToHere.
            (Role Role, string? Special)? role = null;
            if (vocabulary.FindRole(token.Text) is { } r)
            {
                role = (r, null);
            }
            else if (vocabulary.SplitFused(token.Text) is { } fused)
            {
                role = (fused.Role, fused.Special);
            }

            if (role is { } marked && command.Parameters.FirstOrDefault(p => p.Role == marked.Role) is { } roleParameter)
            {
                if (marked.Special is not null || i + 1 < tokens.Count)
                {
                    int index = marked.Special is null ? ++i : i;
                    Token valueToken = marked.Special is not null ? token with { Text = marked.Special }
                        : index == forcedValue ? tokens[index].AsLiteral() : tokens[index];
                    if (Parse(roleParameter, valueToken) is not { } value)
                    {
                        binding.Error = $"{roleParameter.Name} doesn't take '{valueToken.Text}'.";
                        return;
                    }

                    if (!Set(binding, roleParameter, value, index))
                    {
                        return;
                    }
                }

                continue;
            }

            // 2. Option words and keywords. ~ is read as Home, so `Navigate ~` and `Navigate Home` store the same form (D-078).
            if (vocabulary.FindOption(command, token.Text == "~" ? "Home" : token.Text) is { } option)
            {
                if (option.IsKeyword || option.IsFlag)
                {
                    binding.Values[option] = true;
                    if (option.IsKeyword)
                    {
                        binding.KeywordTokens.Add(i);
                    }

                    continue;
                }

                if (i + 1 >= tokens.Count || Parse(option, tokens[i + 1]) is not { } optionValue)
                {
                    binding.Error = $"{option.Name} needs a value.";
                    return;
                }

                if (!Set(binding, option, optionValue, ++i))
                {
                    return;
                }

                continue;
            }

            if (command.Safety != Safety.ReadOnly && token.Is("Preview"))
            {
                binding.Preview = true;
                continue;
            }

            values.Add((token, i));
        }

        // 3. Remaining values fill positional arguments in order; a collection takes all it can.
        List<ParameterDescriptor> open = [.. positional.Where(p => !binding.Values.ContainsKey(p))];
        int next = 0;
        for (int j = 0; j < open.Count && next < values.Count; j++)
        {
            ParameterDescriptor parameter = open[j];
            int requiredAfter = open.Skip(j + 1).Count(p => p.IsRequired);
            int take = parameter.IsList ? Math.Max(1, values.Count - next - requiredAfter) : 1;
            var items = new List<object>();
            for (int k = next; k < next + take; k++)
            {
                if (Parse(parameter, values[k].Token) is not { } value)
                {
                    binding.Error = $"{parameter.Name} doesn't take '{values[k].Token.Text}'.";
                    return;
                }

                items.Add(value);
                Record(binding, parameter, value, values[k].Index);
            }

            binding.Values[parameter] = parameter.IsList ? items : items[0];
            binding.ValueTokens[parameter] = values[next].Index;
            next += take;
        }

        if (next < values.Count)
        {
            binding.Error = $"{command.Word} doesn't take '{values[next].Token.Text}'.";
        }
    }

    /// <summary>Sync validation against the caches: <c>[MustExist]</c> values that definitely don't exist, or are
    /// the wrong kind of thing, and block references, which must always exist (D-078). Unknown existence passes;
    /// the run validates again.</summary>
    private void Validate(Binding binding)
    {
        foreach (ParameterDescriptor parameter in binding.Command.Parameters.Where(p => binding.Values.ContainsKey(p)))
        {
            if (parameter.ValueType == typeof(BlockRef))
            {
                binding.Problems.AddRange(binding.Texts(parameter).Select(value => MissingBlock(parameter, value)).OfType<Problem>());
                continue;
            }

            if (!parameter.MustExist)
            {
                continue;
            }

            foreach (string value in binding.Texts(parameter))
            {
                if ((!TakesSpecialWords(parameter) || SpecialWords.Find(value) is null) && Check(parameter, value) is { } problem)
                {
                    binding.Problems.Add(problem);
                }
            }
        }
    }

    /// <summary>A block reference to a block that isn't in the Console: <c>Undo #999</c> (D-078). <c>Logs#12</c> names
    /// block 12; a range needs both ends.</summary>
    private Problem? MissingBlock(ParameterDescriptor parameter, string value)
    {
        foreach (string end in value[(value.IndexOf('#', StringComparison.Ordinal) + 1)..].Split("-#"))
        {
            if (!int.TryParse(end, NumberStyles.None, CultureInfo.InvariantCulture, out int id)
                || here.Blocks.Find(id) is null)
            {
                return new(parameter, value, "NotFound", $"There is no block #{end}.");
            }
        }

        return null;
    }

    private Problem? Check(ParameterDescriptor parameter, string value)
    {
        Type type = parameter.ValueType;
        if (type == typeof(FilePath) || type == typeof(FolderPath) || type == typeof(FileOrFolder) || type == typeof(ProjectPath))
        {
            if (Locate(value) is not { } path)
            {
                return null;
            }

            PathKind kind = here.Paths.Probe(path);
            string at = string.Equals(path, value, StringComparison.Ordinal) ? "here" : $"at {path}";
            return kind switch
            {
                PathKind.Unknown => null,
                PathKind.None when type == typeof(FilePath) => new(parameter, value, "NotFound", $"No file `{value}` {at}."),
                PathKind.None when type == typeof(FolderPath) => new(parameter, value, "NotFound", $"No folder `{value}` {at}."),
                PathKind.None when type == typeof(ProjectPath) => new(parameter, value, "NotFound", $"No project `{value}` {at}."),
                PathKind.None => new(parameter, value, "NotFound", $"No file or folder `{value}` {at}."),
                PathKind.Folder when type == typeof(FilePath) => new(parameter, value, "WrongKind", $"{value} is a folder."),
                PathKind.File when type == typeof(FolderPath) => new(parameter, value, "WrongKind", $"{value} is a file."),
                PathKind.Folder when type == typeof(ProjectPath) && !here.Paths.HoldsProject(path) =>
                    new(parameter, value, "NotFound", $"No project in `{value}`."),
                PathKind.File when type == typeof(ProjectPath) && !IsProjectFile(value) =>
                    new(parameter, value, "WrongKind", $"{value} isn't a project."),
                _ => null,
            };
        }

        return Exists(parameter, value) == Existence.No && HasCache(type)
            ? new(parameter, value, "NotFound", $"No {parameter.Values!.Name.ToLowerInvariant()} `{value}`.")
            : null;
    }
}
