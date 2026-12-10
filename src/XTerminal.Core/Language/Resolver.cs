using System.Text.Json.Nodes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>What one source makes of a line: a top reading, a chooser, or nothing that fits.</summary>
internal sealed class Outcome
{
    public Reading? Top { get; init; }

    public ChooserReason? Reason { get; init; }

    public IReadOnlyList<Reading> Choices { get; init; } = [];

    /// <summary>Readings that didn't fit, kept for diagnostics.</summary>
    public IReadOnlyList<Binding> Failed { get; init; } = [];

    /// <summary>For a command word with kind words only: the chooser to open when nothing else fits.</summary>
    public Outcome? Fallback { get; init; }

    public string? Teaching { get; init; }

    public bool Fits => Top is not null || Reason is not null;

    public CandidateSource? Source => Top?.Source ?? (Choices.Count > 0 ? Choices[0].Source : null);

    public static Outcome Chooser(ChooserReason reason, IEnumerable<Reading> choices) => new() { Reason = reason, Choices = [.. choices] };
}

/// <summary>A line's resolution before it is published: readings, not yet candidates.</summary>
internal sealed record Analysis(
    EnterAction Enter,
    Reading? Top,
    Reading? RunnerUp,
    ChooserReason? Reason,
    IReadOnlyList<Reading> Choices,
    bool Remember,
    IReadOnlyList<LanguageDiagnostic> Diagnostics,
    string Typed,
    string? Ai = null,
    string? Teaching = null);

/// <summary>The spelling rows that matched a line: the reading of the first that binds and the pack of its row, a
/// teaching row, or the tokens a matched row couldn't use (§4.5 leftover rule). When plugin rows from different packs
/// match with the same rank, <c>Rivals</c> holds each one's reading (D-078).</summary>
internal sealed record SpellingMatch(Reading? Reading, SpellingRow? Teaching, IReadOnlyList<Token>? Leftover, IReadOnlyList<Reading>? Rivals = null,
    string? Pack = null)
{
    public static SpellingMatch None { get; } = new(null, null, null);
}

/// <summary>Resolves one line against one context (architecture §4.3). Depth 0 publishes candidates and the
/// strip; deeper resolvers only check renderings and suggestions, so they never render text themselves.</summary>
internal sealed partial class Resolver
{
    /// <summary>How deep suggestions, teaching rows and CommandLine values may nest, so a pasted line can't exhaust the stack.</summary>
    internal const int MaxDepth = 4;

    private readonly ParseContext _context;
    private readonly VocabularySnapshot _vocabulary;
    private readonly HereSnapshot _here;
    private readonly Binder _binder;
    private readonly int _depth;

    public Resolver(ParseContext context, int depth)
    {
        _context = context;
        _vocabulary = context.Vocabulary as VocabularySnapshot
            ?? throw new ArgumentException("The Vocabulary must come from VocabularySnapshot.Build.", nameof(context));
        _here = context.Here;
        _binder = new Binder(_vocabulary, _here, context.Environment);
        _depth = depth;
    }

    private CommandDescriptor? ProgramCommand => _context.Registry.Commands.FirstOrDefault(c => c.Parameters.Any(p => p.IsRawTail));

    public Interpretation Interpret(string text) => Publish(Analyze(text));

    public Analysis Analyze(string text)
    {
        string typed = text.Trim();
        if (typed.Length == 0)
        {
            return new Analysis(EnterAction.None, null, null, null, [], false, [], typed);
        }

        if (typed[0] == '?')
        {
            return new Analysis(EnterAction.Ask, null, null, null, [], false, [], typed, Ai: typed[1..].Trim());
        }

        // Operators are looked for with both quoting rules: the language's, and the argv rules a Run tail is split by.
        // The rules agree only when they find the same operators at the same places, not just the same number.
        Line line = Tokenizer.Split(typed);
        List<(string Text, int Start)> operators = [.. line.Tokens.Where(Tokenizer.IsOperator).Select(t => (t.Text, t.Start))];
        List<(string Text, int Start)> argvOperators =
            [.. Argv.SplitQuoted(typed).Where(a => !a.Quoted && Tokenizer.IsOperator(a.Text)).Select(a => (a.Text, a.Start))];
        if (operators.Count > 0 || argvOperators.Count > 0)
        {
            return Operators(line, rulesAgree: operators.SequenceEqual(argvOperators));
        }

        Token head = line.Tokens[0];
        List<Token> rest = [.. line.Tokens.Skip(1)];

        // 1. Commands: command word + kind word, or plain readings by shape.
        IReadOnlyList<CommandDescriptor>? group = head.Literal ? null : _vocabulary.FindCommandWord(head.Text);
        Outcome? command = group is null ? null : ResolveWord(group, rest, line, CandidateSource.Command);

        // 2-3. Spellings: word spellings and patterns. A pattern whose head is a command word applies only when the
        // command reading fails (C2), so it can never change what a valid default-word line does.
        Outcome? word = null;
        IReadOnlyList<WordSpelling>? spelled = group is null && !head.Literal ? _vocabulary.FindWordSpelling(head.Text) : null;
        if (spelled is not null)
        {
            group = _vocabulary.ReadingsOf(spelled[0].Word);
            word = spelled.Count == 1 ? Relabel(ResolveWord(group, rest, line, spelled[0].Source), spelled[0]) : RivalWords(spelled, rest, line);
        }

        bool commandWord = command is not null;
        SpellingMatch spelling = command?.Fits == true ? SpellingMatch.None : MatchSpellings(line);

        // 4. An existing path: its item's default action. A command word never falls through to it (C10).
        Reading? path = line.Tokens.Count == 1 ? ExistingPath(line) : null;

        // 5. A program on PATH. Unknown (a cold cache) is never guessed: it only joins a chooser (§4.2).
        Reading? program = head.Literal ? null : ProgramReading(line);
        bool programKnown = program is not null && _here.Programs.IsOnPath(head.Text) == Existence.Yes;

        Outcome? primary = command?.Fits == true ? command
            : PackClash(word, spelled, spelling) is { } clash ? clash
            : word?.Fits == true && (spelling.Reading is null || word.Source <= spelling.Reading.Source) ? word
            : spelling.Rivals is { } rivals ? Outcome.Chooser(ChooserReason.Tie, rivals)
            : spelling.Reading is { CollidesWith: { } other } collides ? Outcome.Chooser(ChooserReason.Collision, [collides, other])
            : spelling.Reading is { } reading ? new Outcome { Top = reading }
            : spelling.Teaching is { } teaching ? Teaching(teaching, rest, line)
            : !commandWord && path is not null ? new Outcome { Top = path }
            : programKnown ? new Outcome { Top = program }
            : program is not null ? PossibleProgram(program, commandWord || word is not null ? null : Unmatched(line, rest))
            : command?.Fallback ?? word?.Fallback ?? (commandWord || word is not null ? null : Unmatched(line, rest));

        var diagnostics = new List<LanguageDiagnostic>();
        if (group is not null)
        {
            diagnostics.AddRange(Hints.CrossWord(group[0].Word, rest, _here, _context.Registry));
        }

        Outcome? failed = command ?? word;
        if (primary?.Top is { } top)
        {
            diagnostics.AddRange(TopDiagnostics(top, group, rest, line, diagnostics));
            if (top.Source == CandidateSource.Program && failed is { Fits: false })
            {
                diagnostics.Add(new LanguageDiagnostic("ProgramReading", Severity.Info,
                    $"{group![0].Word} doesn't take these arguments, so the program {head.Text} runs.", [], 0, typed.Length));
            }
        }
        else if (primary is null && failed is not null)
        {
            diagnostics.AddRange(FailedDiagnostics(failed, group!, rest, line, diagnostics));
        }

        if (primary?.Top?.Source == CandidateSource.Program && spelling.Leftover is { Count: > 0 } leftover)
        {
            string flags = string.Join(' ', leftover.Select(t => t.Text));
            diagnostics.Add(new LanguageDiagnostic("NoDescriptiveForm", Severity.Info,
                $"No descriptive form for `{flags}`; ran {head.Text} directly.", [], leftover[0].Start, leftover[^1].End - leftover[0].Start));
        }

        // The runner-up: the best fitting reading from another source (§4.3).
        Reading? runnerUp = new[] { command?.Top, word?.Top, spelling.Reading, path, program }
            .OfType<Reading>()
            .FirstOrDefault(r => r.Source != primary?.Source);

        if (primary is null)
        {
            return new Analysis(EnterAction.None, null, runnerUp, null, [], false, diagnostics, typed);
        }

        if (primary.Reason is { } reason)
        {
            bool remember = !commandWord && reason is ChooserReason.Fuzzy or ChooserReason.SearchIndex && primary.Choices.Count > 0;
            return new Analysis(EnterAction.Chooser, primary.Choices.Count > 0 ? primary.Choices[0] : null, runnerUp, reason, primary.Choices, remember,
                diagnostics, typed, Teaching: primary.Teaching);
        }

        Binding binding = primary.Top!.Binding;
        EnterAction enter = binding.Runnable ? (binding.Safety == Safety.Destructive ? EnterAction.Confirm : EnterAction.Run)
            : binding.Problems.Count == 0 && binding.Missing.Count > 0 ? EnterAction.Complete
            : EnterAction.None;
        return new Analysis(enter, primary.Top, runnerUp, null, [], false, diagnostics, typed);
    }

    /// <summary>Resolves a command word's readings against the rest of the line (§4.3 steps 2-3).</summary>
    private Outcome ResolveWord(IReadOnlyList<CommandDescriptor> readings, List<Token> rest, Line line, CandidateSource source)
    {
        List<CommandDescriptor> plains = [.. readings.Where(r => r.Kind is null || r.KindOptional)];
        if (rest.Count > 0 && !rest[0].Literal && _vocabulary.FindKinds(readings, rest[0].Text) is { Count: > 0 } kinds)
        {
            List<Token> afterKind = rest[1..];
            List<Binding> kinded = [.. readings
                .Where(r => kinds.Contains(r.Kind ?? string.Empty, StringComparer.OrdinalIgnoreCase))
                .Select(r => _binder.Bind(r, afterKind, line))];

            // Collision: a plain reading would also bind the kind word to something that exists, or might (§4.3 step 2).
            List<Binding> collisions = [.. plains
                .Select(r => _binder.Bind(r, rest, line))
                .Where(b => b.Valid && b.ValueTokens.FirstOrDefault(v => v.Value == 0).Key is { } p && _binder.Exists(p, b.Text(p)!) != Existence.No)];
            if (collisions.Count > 0)
            {
                return Outcome.Chooser(ChooserReason.Collision, kinded.Where(b => b.Valid).Concat(collisions).Select(b => new Reading(b, source)));
            }

            // Plugin packs that spell the kind word as different kinds: their readings are picked among together, like
            // the readings of one word, never by load order (D-078).
            return Pick(kinded, afterKind, line, source);
        }

        if (plains.Count == 0)
        {
            Outcome all = Outcome.Chooser(ChooserReason.NoPlainReading, readings.Select(r => new Reading(_binder.Bind(r, [], line), source)));
            return rest.Count == 0 ? all : new Outcome { Fallback = all };
        }

        return Pick([.. plains.Select(r => _binder.Bind(r, rest, line))], rest, line, source);
    }

    /// <summary>Picks among readings of one word: the unique runnable one, a tie, or the best one that doesn't run.</summary>
    private Outcome Pick(List<Binding> bindings, List<Token> tokens, Line line, CandidateSource source)
    {
        List<Binding> valid = [.. bindings.Where(b => b.Valid)];
        if (valid.Count == 0)
        {
            return new Outcome { Failed = bindings };
        }

        // Keyword beats value: a token that is a command word starts the CommandLine reading (Watch Test), and
        // that line must run on its own (OP-08).
        if (valid.Any(b => b.UsedCommandLine))
        {
            valid = [.. valid.Where(b => b.UsedCommandLine)];
            valid.ForEach(CheckCommandLine);
        }

        // Ranked: runnable first, then the reading that needs least (Run before Run program).
        List<Binding> runnable = [.. valid.Where(b => b.Runnable).OrderBy(b => b.Command.Parameters.Count(p => p.IsRequired))];
        if (runnable.Count > 1)
        {
            // Existence is consulted for the recorded Run tie: keep the readings whose values might exist.
            List<Binding> possible = [.. runnable.Where(b => _binder.ExistenceOf(b) != Existence.No)];
            if (possible.Count != 1)
            {
                return Outcome.Chooser(ChooserReason.Tie, (possible.Count > 1 ? possible : runnable).Select(b => new Reading(b, source)));
            }

            runnable = possible;
        }

        Binding top = runnable.Count == 1 ? runnable[0]
            : valid.OrderBy(b => b.Problems.Count > 0 ? 1 : 0).ThenBy(b => b.Missing.Count).First();

        if (Collision(top, tokens, index => _binder.Bind(top.Command, tokens, line, forcedValue: index)) is { } alternative)
        {
            return Outcome.Chooser(ChooserReason.Collision, [new Reading(top, source), new Reading(alternative, source)]);
        }

        return new Outcome { Top = new Reading(top, source) };
    }

    /// <summary>Collision (§4.3): a keyword or special word that also names something that exists, or might (Navigate Up
    /// with a folder Up, Delete Last with a folder Last). Returns the reading that takes the token as a literal value.</summary>
    private Binding? Collision(Binding top, List<Token> tokens, Func<int, Binding> literalAt)
    {
        var tried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (int index in top.KeywordTokens.Concat(top.SpecialTokens))
        {
            if (!tried.Add(tokens[index].Text))
            {
                continue;
            }

            Binding alternative = literalAt(index);
            if (alternative.Valid && alternative.TokenValues.TryGetValue(index, out (ParameterDescriptor Parameter, string Value) literal)
                && _binder.Exists(literal.Parameter, literal.Value) != Existence.No)
            {
                return alternative;
            }
        }

        return null;
    }

    /// <summary>A <see cref="CommandLine"/> value (<c>Watch Test</c>; not a <see cref="CommandRef"/>) must itself resolve to one runnable line that may be repeated:
    /// ReadOnly, <c>Build</c> or <c>Test</c>, never Destructive (OP-08). Otherwise the reading gets a problem.</summary>
    private void CheckCommandLine(Binding binding)
    {
        if (binding.Values.Keys.FirstOrDefault(p => p.ValueType == typeof(CommandLine)) is not { } parameter
            || binding.Text(parameter) is not { } text)
        {
            return;
        }

        string word = binding.Command.Word;
        if (_depth >= MaxDepth)
        {
            binding.Problems.Add(new Problem(parameter, text, "CommandLine", $"{word} lines can't be nested this deep."));
            return;
        }

        Analysis inner = new Resolver(_context, _depth + 1).Analyze(text);
        string? message = inner.Enter switch
        {
            // Compared by default word, so a renamed Watch is still a Watch (D-078).
            EnterAction.Run when string.Equals(inner.Top?.Binding.Command.Word, binding.Command.Word, StringComparison.Ordinal) =>
                $"{word} can't {word.ToLowerInvariant()} another {word}.",
            EnterAction.Run when inner.Top is { } top && LanguageDefaults.Repeatable(top.Binding) => null,
            EnterAction.Run or EnterAction.Confirm =>
                $"{word} repeats only ReadOnly commands, Build and Test; `{text}` is {inner.Top!.Binding.Safety}.",
            EnterAction.Chooser => $"`{text}` has more than one reading; {word} needs a line that runs on its own.",
            _ => $"`{text}` can't run as written, so {word} can't repeat it.",
        };
        if (message is not null)
        {
            binding.Problems.Add(new Problem(parameter, text, "CommandLine", message));
        }
    }

    private static Outcome Relabel(Outcome outcome, WordSpelling word)
    {
        Reading Label(Reading r) => new(r.Binding, word.Source) { Spelling = word.Spelling, Arrow = word.Arrow };
        return new Outcome
        {
            Top = outcome.Top is null ? null : Label(outcome.Top),
            Reason = outcome.Reason,
            Choices = [.. outcome.Choices.Select(Label)],
            Failed = outcome.Failed,
            Fallback = outcome.Fallback is null ? null : Relabel(outcome.Fallback, word),
        };
    }

    /// <summary>Plugin packs that spell one word as different command words: the chooser offers what each makes of the
    /// line. Nothing depends on load order (D-078).</summary>
    private Outcome RivalWords(IReadOnlyList<WordSpelling> spellings, List<Token> rest, Line line)
    {
        List<Outcome> outcomes = [.. spellings.Select(s => Relabel(ResolveWord(_vocabulary.ReadingsOf(s.Word), rest, line, s.Source), s))];
        List<Reading> choices = [.. outcomes.SelectMany(o => o.Top is { } top ? [top] : o.Choices)];
        return choices.Count > 0 ? Outcome.Chooser(ChooserReason.Tie, choices) : outcomes[0];
    }

    /// <summary>A plugin pack's word spelling and another plugin pack's spelling row that read the line as different
    /// forms: the chooser offers both. Trying word spellings before rows is an order too, so it never decides (D-078).</summary>
    private static Outcome? PackClash(Outcome? word, IReadOnlyList<WordSpelling>? spelled, SpellingMatch spelling)
    {
        if (word is not { Fits: true } || spelled is null || spelling.Reading is not { Source: CandidateSource.PluginSpelling } row
            || !spelled.All(s => s.Source == CandidateSource.PluginSpelling) || spelled.All(s => s.Pack == spelling.Pack))
        {
            return null;
        }

        List<Reading> choices = [];
        foreach (Reading reading in (word.Top is { } top ? [top] : word.Choices).Concat(spelling.Rivals ?? [row]))
        {
            if (choices.TrueForAll(c => c.Form.ToJson() != reading.Form.ToJson()))
            {
                choices.Add(reading);
            }
        }

        return choices.Count > 1 ? Outcome.Chooser(ChooserReason.Tie, choices) : null;
    }

    private Reading? ExistingPath(Line line)
    {
        string? id = _here.Paths.Probe(line.Tokens[0].Text) switch
        {
            PathKind.Folder => LanguageDefaults.FolderAction,
            PathKind.File => LanguageDefaults.FileAction,
            _ => null,
        };
        if (id is null || _context.Registry.Find(id) is not { } command)
        {
            return null;
        }

        Binding binding = _binder.Bind(command, line.Tokens, line, forcedValue: 0);
        return binding.Runnable ? new Reading(binding, CandidateSource.ExistingPath) : null;
    }

    private Reading? ProgramReading(Line line)
    {
        if (_here.Programs.IsOnPath(line.Tokens[0].Text) == Existence.No || ProgramCommand is not { } command)
        {
            return null;
        }

        Binding binding = _binder.Bind(command, line.Tokens, line);
        return binding.Valid ? new Reading(binding, CandidateSource.Program) : null;
    }

    /// <summary>A program whose PATH existence is unknown: offered in the chooser beside what else fits, never run (§4.2).</summary>
    private static Outcome PossibleProgram(Reading program, Outcome? unmatched) =>
        Outcome.Chooser(unmatched?.Reason ?? ChooserReason.Collision, [.. unmatched?.Choices ?? [], program]);

    /// <summary>Nothing fits: fuzzy corrections, else the search index, plus the explicit <c>Run cmd /d /c</c>
    /// candidate for unmapped cmd built-ins (§4.5). Never runs on its own.</summary>
    private Outcome Unmatched(Line line, List<Token> rest)
    {
        Token head = line.Tokens[0];
        if (!head.Literal && _vocabulary.FindSearchOnly(head.Text) is null && Fuzzy(head, rest, line) is { Count: > 0 } fuzzy)
        {
            return Outcome.Chooser(ChooserReason.Fuzzy, fuzzy);
        }

        List<Reading> found = SearchIndex(line);
        if (!head.Literal && LanguageDefaults.CmdBuiltIns.Contains(head.Text) && ProgramCommand is { } command
            && _here.Programs.IsOnPath("cmd") != Existence.No)
        {
            found.Add(new Reading(Binder.BindProgram(command, "cmd", ["/d", "/c", .. Argv.Split(line.Text)]), CandidateSource.Program));
        }

        return Outcome.Chooser(ChooserReason.SearchIndex, found);
    }

    /// <summary>Fuzzy corrections of the head (a prefix, or one or two edits). They count only if the corrected line binds.</summary>
    private List<Reading> Fuzzy(Token head, List<Token> rest, Line line)
    {
        var found = new List<Reading>();
        if (head.Text.Length < 3)
        {
            return found;
        }

        int allowed = head.Text.Length <= 4 ? 1 : 2;
        foreach ((string word, List<CommandDescriptor> readings) in _vocabulary.CommandWords)
        {
            if (!word.StartsWith(head.Text, StringComparison.OrdinalIgnoreCase) && Hints.Distance(head.Text, word) > allowed)
            {
                continue;
            }

            Outcome outcome = ResolveWord(readings, rest, line, CandidateSource.Fuzzy);
            if (outcome.Top is { } top)
            {
                found.Add(top);
            }
            else if (outcome.Reason is ChooserReason.Tie or ChooserReason.Collision)
            {
                found.AddRange(outcome.Choices);
            }
        }

        return found;
    }

    /// <summary>The search index by keyword: command words, kind words and search-only synonyms (§4.3, §9.6).</summary>
    private List<Reading> SearchIndex(Line line)
    {
        var scores = new Dictionary<CommandDescriptor, int>();
        foreach (Token token in line.Tokens.Where(t => !t.Literal))
        {
            IEnumerable<CommandDescriptor> hits = (_vocabulary.FindCommandWord(token.Text) ?? [])
                .Concat(_vocabulary.FindSearchOnly(token.Text) is { } target ? _vocabulary.ReadingsOf(target) : [])
                .Concat(_context.Registry.Commands.Where(c => string.Equals(c.Kind, token.Text, StringComparison.OrdinalIgnoreCase)));
            foreach (CommandDescriptor hit in hits)
            {
                scores[hit] = scores.GetValueOrDefault(hit) + 1;
            }
        }

        return [.. scores.OrderByDescending(s => s.Value).Take(10)
            .Select(s => new Reading(_binder.Bind(s.Key, [], line), CandidateSource.SearchIndex))];
    }

    /// <summary>A teaching-only row explains and suggests, never runs (AQ-80a). The rest of the line is suggested.</summary>
    private Outcome Teaching(SpellingRow row, List<Token> rest, Line line)
    {
        List<Reading> choices = [];
        if (rest.Count > 0 && Suggest(line.Slice(rest[0], rest[^1])) is { } suggestion)
        {
            choices.Add(suggestion);
        }

        return new Outcome { Reason = ChooserReason.Teaching, Choices = choices, Teaching = row.Teach };
    }

    /// <summary>A line with shell operators (AQ-78): never argv. The chooser offers each part's translation. When the
    /// language's quotes and the argv rules disagree about the line (<c>\"</c> escapes), no part is offered, because a
    /// part split by one rule could cut an argument of the other.</summary>
    private Analysis Operators(Line line, bool rulesAgree)
    {
        var choices = new List<Reading>();
        var part = new List<Token>();
        foreach (Token token in rulesAgree ? line.Tokens.Append(new Token(";", line.Text.Length, line.Text.Length, false)) : [])
        {
            if (!Tokenizer.IsOperator(token))
            {
                part.Add(token);
                continue;
            }

            if (part.Count > 0 && Suggest(line.Slice(part[0], part[^1])) is { } suggestion)
            {
                choices.Add(suggestion);
            }

            part.Clear();
        }

        Token? first = line.Tokens.FirstOrDefault(Tokenizer.IsOperator);
        string symbol = first?.Text ?? Argv.SplitQuoted(line.Text).First(a => !a.Quoted && Tokenizer.IsOperator(a.Text)).Text;
        string message = rulesAgree
            ? $"xTerminal runs one command per line, so `{symbol}` isn't passed to a program. Enter opens the chooser with each part."
            : $"xTerminal runs one command per line, so `{symbol}` isn't passed to a program. Quotes escaped with \\\" are read differently by programs, so no part is offered: quote the whole argument, or write one command per line.";
        var diagnostic = new LanguageDiagnostic("ShellOperators", Severity.Error, message,
            [.. choices.Select(c => Render(c.Form, userWords: false, strategy: 0))], first?.Start ?? 0, first is null ? line.Text.Length : first.End - first.Start);
        return new Analysis(EnterAction.Chooser, choices.FirstOrDefault(), null, ChooserReason.ShellOperators, choices, false, [diagnostic], line.Text);
    }

    /// <summary>The reading a piece of text resolves to, for suggestions; never a fuzzy or index guess, nor the
    /// cmd candidate that comes with an index result (it is not offered for operator lines, §4.5).</summary>
    private Reading? Suggest(string text)
    {
        if (_depth >= MaxDepth)
        {
            return null;
        }

        Analysis analysis = new Resolver(_context, _depth + 1).Analyze(text);
        return analysis.Reason is not (ChooserReason.Fuzzy or ChooserReason.SearchIndex)
            && analysis.Top is { Source: not (CandidateSource.Fuzzy or CandidateSource.SearchIndex) } top && top.Binding.Valid ? top : null;
    }

    // ---- Spellings (§4.5) -------------------------------------------------------------------------------

    private SpellingMatch MatchSpellings(Line line)
    {
        SpellingRow? teaching = null;
        IReadOnlyList<Token>? leftover = null;
        foreach (SpellingRow row in _vocabulary.Spellings)
        {
            if (!TryMatch(row, line.Tokens, out List<(string Name, Token Token)> captures))
            {
                continue;
            }

            if (row.Teach is not null)
            {
                teaching ??= row;
                continue;
            }

            (Reading? reading, IReadOnlyList<Token> unused) = BindSpelling(row, captures, line.Tokens.Skip(row.Pattern.Count).ToList(), line);
            if (reading is not null)
            {
                return new SpellingMatch(reading, null, null, RivalRows(row, reading, line), row.Pack);
            }

            leftover ??= unused;
        }

        return new SpellingMatch(null, teaching, leftover);
    }

    /// <summary>Plugin rows from other packs with the same rank that also match the line and lead to another form: the
    /// rows' order is load order, so the chooser opens instead (D-078). Null when there are none.</summary>
    private List<Reading>? RivalRows(SpellingRow first, Reading reading, Line line)
    {
        if (first.Source != CandidateSource.PluginSpelling)
        {
            return null;
        }

        List<Reading> rivals = [reading];
        foreach (SpellingRow row in _vocabulary.Spellings.Where(r => r.Source == first.Source && r.Pattern.Count == first.Pattern.Count
            && r.Teach is null && r.Pack != first.Pack))
        {
            if (TryMatch(row, line.Tokens, out List<(string Name, Token Token)> captures)
                && BindSpelling(row, captures, [.. line.Tokens.Skip(row.Pattern.Count)], line).Reading is { } other
                && rivals.TrueForAll(r => r.Form.ToJson() != other.Form.ToJson()))
            {
                rivals.Add(other);
            }
        }

        return rivals.Count > 1 ? rivals : null;
    }

    private static bool TryMatch(SpellingRow row, IReadOnlyList<Token> tokens, out List<(string Name, Token Token)> captures)
    {
        captures = [];
        if (tokens.Count < row.Pattern.Count)
        {
            return false;
        }

        for (int i = 0; i < row.Pattern.Count; i++)
        {
            PatternPart part = row.Pattern[i];
            Token token = tokens[i];
            if (part.Capture is { } name)
            {
                if (part.Prefix is not { } prefix)
                {
                    // A flag is never a captured value: `git add -A` isn't `Stage -A` (§4.5 leftover rule).
                    if (!token.Literal && IsFlag(token.Text))
                    {
                        return false;
                    }

                    captures.Add((name, token));
                    continue;
                }

                if (token.Quoted || token.Text.Length <= prefix.Length || !token.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                captures.Add((name, token.Skip(prefix.Length)));
                continue;
            }

            // Words match in any casing; flags (-d, /s) match exactly, so -D never reaches a -d row, unless the row
            // says its flags ignore case (D-078).
            // A quoted "~" matches a literal ~ like an unquoted one (D-079): cd "~" reads like cd ~.
            if ((token.Literal && !token.IsTilde) || !part.Literals.Any(literal => string.Equals(literal, token.Text,
                !row.IgnoreCase && (literal.StartsWith('-') || literal.StartsWith('/')) ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Binds a spelling row to its id: captures and fixed args fill the named parameters, mapped flags set
    /// options, accepted flags are dropped with a note, and the remaining tokens bind as usual. Leftovers are never
    /// guessed or dropped (§4.5); <c>cd Program Files</c> binds one greedy final folder path.</summary>
    private (Reading? Reading, IReadOnlyList<Token> Unused) BindSpelling(SpellingRow row, List<(string Name, Token Token)> captures, List<Token> leftover, Line line)
    {
        CommandDescriptor target = _context.Registry.Find(row.Id!)!;
        var seed = new Dictionary<ParameterDescriptor, object>();
        foreach ((string name, Token token) in captures)
        {
            ParameterDescriptor? parameter = Parameter(target, name);
            object? value = parameter?.Values is null ? null : _binder.Parse(parameter, token) ?? (token.Quoted ? null : _binder.Parse(parameter, token.AsQuoted()));
            if (value is null)
            {
                return (null, leftover);
            }

            seed[parameter!] = parameter!.IsList ? new List<object> { value } : value;
        }

        foreach ((string name, JsonNode? node) in row.Args)
        {
            if (Parameter(target, name) is not { } parameter || node is not JsonValue value)
            {
                return (null, leftover);
            }

            object? parsed = value.TryGetValue(out bool flag) ? (flag ? true : null) : parameter.Values?.Parse(new ValueToken(value.ToString(), false));
            if (parsed is not null)
            {
                seed[parameter] = parsed;
            }
        }

        var notes = new List<LanguageDiagnostic>();
        var tokens = new List<Token>();
        foreach (Token token in leftover)
        {
            if (token.Literal || Flags(row, token.Text) is not { } flags)
            {
                // An unknown flag is never guessed as a value or dropped: the row doesn't apply (`git status -sb`).
                if (!token.Literal && IsFlag(token.Text))
                {
                    return (null, leftover);
                }

                tokens.Add(token);
                continue;
            }

            foreach (string flag in flags)
            {
                if (row.Flags.TryGetValue(flag, out string? option) && Parameter(target, option) is { } parameter)
                {
                    seed[parameter] = true;
                }
                else
                {
                    notes.Add(new LanguageDiagnostic("FlagWithoutMeaning", Severity.Info,
                        $"`{flag}` has no meaning here: {row.Accepted[flag]}", [], token.Start, token.End - token.Start));
                }
            }
        }

        Binding binding = _binder.Bind(target, tokens, line, seed);
        if (!binding.Valid && tokens.Count > 1 && tokens.All(t => !t.Literal)
            && target.Parameters.Where(p => p.Position is not null && !seed.ContainsKey(p)).ToList() is [{ ValueType: var type }] && type == typeof(FolderPath))
        {
            var joined = new Token(line.Slice(tokens[0], tokens[^1]), tokens[0].Start, tokens[^1].End, Quoted: true);
            Binding greedy = _binder.Bind(target, [joined], line, seed);
            if (greedy.Runnable)
            {
                binding = greedy;
            }
        }

        if (!binding.Valid)
        {
            return (null, tokens);
        }

        Binding? other = binding.Runnable ? Collision(binding, tokens, index => _binder.Bind(target, tokens, line, seed, forcedValue: index)) : null;
        return (new Reading(binding, row.Source)
        {
            Spelling = row.Match,
            Arrow = row.Arrow,
            Notes = notes,
            CollidesWith = other is null ? null : new Reading(other, row.Source) { Spelling = row.Match, Arrow = row.Arrow },
        }, tokens);
    }

    /// <summary>The known flags a token stands for: itself, or a bundle of single-letter flags (<c>-rf</c> = <c>-r -f</c>).</summary>
    private static string[]? Flags(SpellingRow row, string text)
    {
        bool Known(string flag) => row.Flags.ContainsKey(flag) || row.Accepted.ContainsKey(flag);
        if (Known(text))
        {
            return [text];
        }

        if (text.Length > 2 && text[0] == '-' && text[1..].All(char.IsAsciiLetter))
        {
            string[] bundle = [.. text[1..].Select(c => "-" + c)];
            return bundle.All(Known) ? bundle : null;
        }

        return null;
    }

    /// <summary>A dash flag: <c>-A</c>, <c>--force</c>; not <c>-</c> alone or a negative number.</summary>
    private static bool IsFlag(string text) => text.Length > 1 && text[0] == '-' && (char.IsAsciiLetter(text[1]) || text[1] == '-');

    private static ParameterDescriptor? Parameter(CommandDescriptor command, string name) =>
        command.Parameters.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    // ---- Diagnostics --------------------------------------------------------------------------------------

    private List<LanguageDiagnostic> TopDiagnostics(Reading top, IReadOnlyList<CommandDescriptor>? group, List<Token> rest, Line line,
        List<LanguageDiagnostic> existing)
    {
        Binding binding = top.Binding;
        List<LanguageDiagnostic> list = [.. top.Notes, .. binding.Notes];
        if (binding.Missing.Count > 0)
        {
            list.Add(MissingArgument(top));
        }

        bool hinted = existing.Any(d => d.Code == "CrossWordHint");
        foreach (Problem problem in binding.Problems)
        {
            List<string> kinds = group is null || top.Source is CandidateSource.ExistingPath or CandidateSource.Program ? [] : KindHints(group, rest, line);
            if (kinds.Count > 0)
            {
                list.Add(new LanguageDiagnostic("KindHint", Severity.Error, $"{problem.Message} Did you mean `{kinds[0]}`?", kinds, 0, line.Text.Length));
            }
            else if (!hinted)
            {
                IReadOnlyList<string> suggestions = problem.Code == "NotFound" && problem.Parameter.ValueType == typeof(FolderPath)
                    ? [.. Hints.SimilarFolders(problem.Value, _here).Select(f => Render(top.Form.With(problem.Parameter.Name, problem.Value, f), false, 0))]
                    : [];
                list.Add(new LanguageDiagnostic(problem.Code, Severity.Error, problem.Message, suggestions, 0, line.Text.Length));
            }
        }

        return list;
    }

    private List<LanguageDiagnostic> FailedDiagnostics(Outcome failed, IReadOnlyList<CommandDescriptor> group, List<Token> rest, Line line,
        List<LanguageDiagnostic> existing)
    {
        List<string> kinds = KindHints(group, rest, line);
        if (kinds.Count > 0)
        {
            return [new LanguageDiagnostic("KindHint", Severity.Error, $"Did you mean `{kinds[0]}`?", kinds, 0, line.Text.Length)];
        }

        if (existing.Any(d => d.Code == "CrossWordHint") || (failed.Failed.Count > 0 ? failed.Failed[0].Error : null) is not { } error)
        {
            return [];
        }

        return [new LanguageDiagnostic("InvalidArguments", Severity.Error, error, [], 0, line.Text.Length)];
    }

    /// <summary>Kind hints (§4.1): a kinded sibling that would bind the same arguments to something that exists.</summary>
    private List<string> KindHints(IReadOnlyList<CommandDescriptor> group, List<Token> rest, Line line) =>
        [.. group.Where(c => c.Kind is not null && !c.KindOptional)
            .Select(c => _binder.Bind(c, rest, line))
            .Where(b => b.Runnable && rest.Count > 0 && _binder.ExistenceOf(b) == Existence.Yes)
            .Select(b => Render(b.ToForm(), false, 0))];

    /// <summary>Nothing is guessed: the hint proposes <c>ToHere</c> for a missing destination, and <c>Copy #n</c> when
    /// <c>Last</c> was meant as the block (§4.2, §4.4).</summary>
    private LanguageDiagnostic MissingArgument(Reading top)
    {
        Binding binding = top.Binding;
        CommandDescriptor command = binding.Command;
        var suggestions = new List<string>();
        string text = Render(top.Form, false, 0);
        foreach (ParameterDescriptor parameter in binding.Missing.Where(p => p.Role == Role.Goal && p.Values?.Shape == ValueShape.Path))
        {
            suggestions.Add($"{text} {_vocabulary.RoleWord(Role.Goal, userWords: false)}Here");
        }

        bool last = binding.Values.Keys.Any(p => binding.Texts(p).Any(v => string.Equals(v, "Last", StringComparison.OrdinalIgnoreCase)));
        if (last && _here.Blocks.Last is { } block)
        {
            suggestions.AddRange(_vocabulary.ReadingsOf(command.Word)
                .Where(c => c != command && c.Kind is null
                    && c.Parameters.Where(p => p.IsRequired).ToList() is [{ ValueType: var type }] && type == typeof(BlockRef))
                .Select(c => $"{c.Word} #{block.Id}"));
        }

        string names = string.Join(" and ", binding.Missing.Select(p => p.Name));
        return new LanguageDiagnostic("MissingArgument", Severity.Info, $"{command.Word} needs {names}.", suggestions, 0, 0);
    }

    private static string Quote(string text) => "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
