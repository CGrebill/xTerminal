using XTerminal.Extensibility;

namespace XTerminal.Core.Language;

/// <summary>Rendering: id forms to text (§4.10), candidates and the interpretation strip (§4.8).</summary>
internal sealed partial class Resolver
{
    /// <summary>Renders a form and checks that the text parses back to it; otherwise adds the kind word, writes a Home
    /// path as <c>~\…</c> (quoted when needed, D-079), then quotes values (§4.10). A literal special word is already
    /// stored as <c>.\Last</c>, so <c>.\</c> needs no strategy of its own. When no text parses back exactly, the result
    /// fails and says so (D-078): nothing is stored as text that reads differently. A candidate's shown text falls back
    /// to the plain render (see ToCandidate). Only the top resolver checks, so checking never recurses.</summary>
    public RenderResult RenderChecked(CommandForm form, bool userWords)
    {
        if (_context.Registry.Find(form.Id) is null)
        {
            return new RenderResult(null, $"There is no command with the id '{form.Id}'.");
        }

        string json = form.ToJson();
        var tried = new HashSet<string>(StringComparer.Ordinal);
        for (int strategy = 0; strategy < _strategies; strategy++)
        {
            string text = Render(form, userWords, strategy);
            if (!tried.Add(text))
            {
                continue;
            }

            Analysis again = new Resolver(_context, _depth + 1).Analyze(text);
            if (again.Enter != EnterAction.Chooser && again.Top is { Source: CandidateSource.Command } top && top.Form.ToJson() == json)
            {
                return new RenderResult(text, null);
            }
        }

        return new RenderResult(null, $"No text reads back as this {form.Id} form; `{Render(form, userWords, 0)}` reads differently.");
    }

    /// <summary>The number of rendering strategies <see cref="RenderChecked"/> tries.</summary>
    private const int _strategies = 5;

    /// <summary>Renders a form as text. Strategy 0 is the plain form, 1 adds an optional kind word, and 2 is 0 with Home
    /// paths written <c>~\…</c> (D-079: <c>Home\…</c> may collide with an existing <c>.\Home\…</c>). 3 adds the kind
    /// word and quotes every value that a quoted token still reaches, and 4 is 3 with Home paths written <c>~\…</c>. A
    /// Home path that needs quotes for a space is written <c>"~\…"</c> in every strategy, because <c>"Home\…"</c> is the
    /// folder <c>.\Home\…</c>. No command yet needs both the kind word and <c>~\…</c> without quoting, so there is no
    /// strategy for that alone (D-048).</summary>
    public string Render(CommandForm form, bool userWords, int strategy)
    {
        if (_context.Registry.Find(form.Id) is not { } command)
        {
            return form.Id;
        }

        var parts = new List<string> { _vocabulary.Word(command, userWords) };
        if (command.Kind is not null && (!command.KindOptional || strategy is 1 or >= 3))
        {
            parts.Add(_vocabulary.Kind(command, userWords)!);
        }

        IEnumerable<ParameterDescriptor> arguments = command.Parameters
            .Where(p => !p.IsOptionLike && !p.IsRawTail)
            .OrderBy(p => p.Position ?? int.MaxValue);
        foreach (ParameterDescriptor parameter in arguments)
        {
            IReadOnlyList<string> values = Values(form.Get(parameter.Name));
            if (values.Count == 0)
            {
                continue;
            }

            if (parameter.Role is { } role)
            {
                string roleWord = _vocabulary.RoleWord(role, userWords);
                if (values.Count == 1 && SpecialWords.Find(values[0]) is { } special)
                {
                    parts.Add(roleWord + special);
                    continue;
                }

                parts.Add(roleWord);
            }

            parts.AddRange(values.Select(v => RenderValue(parameter, v, strategy)));
            if (parameter.Position == 0 && command.Parameters.FirstOrDefault(p => p.IsRawTail) is { } rawTail)
            {
                parts.AddRange(Values(form.Get(rawTail.Name)).Select(Argv.Quote));
            }
        }

        foreach (ParameterDescriptor option in command.Parameters.Where(p => p.IsOptionLike))
        {
            switch (form.Get(option.Name))
            {
                case true:
                    parts.Add(_vocabulary.Option(option, userWords));
                    break;
                case string value:
                    parts.Add(_vocabulary.Option(option, userWords));
                    parts.Add(RenderValue(option, value, strategy));
                    break;
            }
        }

        if (form.Get("Preview") is true)
        {
            parts.Add("Preview");
        }

        return string.Join(' ', parts);
    }

    private static IReadOnlyList<string> Values(object? value) => value switch
    {
        string text => [text],
        IReadOnlyList<string> list => list,
        _ => [],
    };

    private static string RenderValue(ParameterDescriptor parameter, string value, int strategy)
    {
        ValueShape? shape = parameter.Values?.Shape;
        if (shape == ValueShape.CommandLine)
        {
            return value;
        }

        bool needsQuotes = value.Length == 0 || value.Any(c => char.IsWhiteSpace(c) || c == '"');
        // A quoted "Home\…" is the folder .\Home\…, so a Home path that needs quotes is always written "~\…" (D-079).
        bool quoteAll = strategy >= 3;
        if (Binder.TakesSpecialWords(parameter) && Tilde(value) is { } tilde && (needsQuotes || strategy is 2 or 4))
        {
            return needsQuotes || (quoteAll && value != "Home") ? Quote(tilde) : tilde;
        }

        bool quote = needsQuotes || shape == ValueShape.Text || (quoteAll && SpecialWords.Find(value) is null);
        if (quote && shape == ValueShape.Assignment && value.IndexOf('=', StringComparison.Ordinal) is int equals and > 0)
        {
            return value[..(equals + 1)] + Quote(value[(equals + 1)..]);
        }

        return quote && parameter.Values?.Parse(new ValueToken(value, Quoted: true)) is not null ? Quote(value) : value;
    }

    /// <summary>A Home path written with <c>~</c>: <c>Home</c> → <c>~</c>, <c>Home\My Docs</c> → <c>~\My Docs</c>. Null for
    /// any other value. A quoted <c>~</c> still means Home (D-079), so the result may be quoted.</summary>
    private static string? Tilde(string value)
    {
        // Only the forms ~ binds to: Home, and Home\ with the rest as typed.
        if (string.Equals(value, "Home", StringComparison.Ordinal))
        {
            return "~";
        }

        return value.StartsWith(@"Home\", StringComparison.Ordinal) ? "~" + value[4..] : null;
    }

    // ---- Publishing --------------------------------------------------------------------------------------

    private Interpretation Publish(Analysis analysis)
    {
        Candidate? top = analysis.Top is null ? null : ToCandidate(analysis.Top, analysis.Typed, arrow: analysis.Enter != EnterAction.Chooser);
        Candidate? runnerUp = analysis.RunnerUp is null ? null : ToCandidate(analysis.RunnerUp, analysis.Typed, arrow: false);
        Candidate[] choices = [.. analysis.Choices.Select(r => ReferenceEquals(r, analysis.Top) && top is not null ? top : ToCandidate(r, analysis.Typed, arrow: false))];
        string? footer = analysis.Reason == ChooserReason.SearchIndex
            ? (choices.Length == 0 ? "Nothing found. " : "Not here? ") + "Show commands lists every command; F1 opens help."
            : null;
        IReadOnlyList<string> strip = _depth == 0 ? Strip(analysis, top, runnerUp) : [];
        return new Interpretation(analysis.Enter, top, runnerUp, analysis.Reason, choices, analysis.Remember, analysis.Diagnostics,
            strip, footer, analysis.Ai, analysis.Teaching);
    }

    private Candidate ToCandidate(Reading reading, string typed, bool arrow)
    {
        CommandForm form = reading.Form;
        Binding binding = reading.Binding;
        string text = (_depth == 0 ? RenderChecked(form, userWords: false).Text : null) ?? Render(form, userWords: false, strategy: 0);
        // A never from a pack hides the arrow only on ReadOnly readings; only the user's own rows hide it on others (§4.5, D-078).
        bool hidden = reading.Arrow == ArrowMode.Never && (reading.Source == CandidateSource.UserSpelling || binding.Safety == Safety.ReadOnly);
        bool shows = arrow && _depth == 0 && !hidden
            && reading.Source is CandidateSource.UserSpelling or CandidateSource.PluginSpelling or CandidateSource.BuiltInSpelling or CandidateSource.Program;
        string? arrowText = shows ? $"{typed} → {RenderChecked(form, userWords: true).Text ?? Render(form, userWords: true, strategy: 0)}" : null;
        return new Candidate(reading.Source, form, text, binding.Safety, binding.Runnable, [.. binding.Missing.Select(p => p.Name)],
            reading.Spelling, arrowText)
        { Binding = binding };
    }

    // ---- The interpretation strip (§4.8) ------------------------------------------------------------------

    private List<string> Strip(Analysis analysis, Candidate? top, Candidate? runnerUp)
    {
        var lines = new List<string>();
        if (analysis.Enter == EnterAction.Chooser)
        {
            lines.Add("Enter opens the chooser: " + analysis.Reason switch
            {
                ChooserReason.Collision => "a word here also names something that exists.",
                ChooserReason.Tie => "more than one reading fits.",
                ChooserReason.NoPlainReading => "say which kind.",
                ChooserReason.Fuzzy => "that isn't a command word; did you mean one of these?",
                ChooserReason.ShellOperators => "xTerminal runs one command per line.",
                ChooserReason.Teaching => analysis.Teaching,
                _ => "no command matches.",
            });
        }
        else if (analysis.Top is { } reading)
        {
            List<string> undo = [];
            lines.Add(string.Equals(reading.Binding.Command.Id, LanguageDefaults.UndoAction, StringComparison.Ordinal)
                ? UndoStripLine(reading.Binding, undo)
                : StripLine(reading.Binding));
            lines.AddRange(undo);
            if (RecycleNote(reading.Binding) is { } note)
            {
                lines.Add(note);
            }

            if (top?.Arrow is { } arrow)
            {
                lines.Add(arrow);
            }

            if (reading.Binding.Missing.Count > 0)
            {
                lines.Add(Render(reading.Form, userWords: true, strategy: 0) + string.Concat(reading.Binding.Missing.Select(p =>
                    p.Role is { } role ? $" {_vocabulary.RoleWord(role, userWords: true)} ‹{p.Name}›" : $" ‹{p.Name}›")));
            }

            if (string.Equals(reading.Binding.Command.Word, "Run", StringComparison.Ordinal)
                && reading.Binding.Command.Parameters.FirstOrDefault(p => p.ValueType == typeof(BlockRef)) is { } block
                && reading.Binding.Text(block) is { } reference && int.TryParse(reference.TrimStart('#'), out int id)
                && _here.Blocks.Find(id) is { State: BlockState.Running })
            {
                lines.Add($"stops #{id}, then runs it again");
            }
        }

        lines.AddRange(analysis.Diagnostics.Select(d => d.Message));
        if (runnerUp is not null && analysis.RunnerUp is { } second)
        {
            lines.Add(second.Source == CandidateSource.ExistingPath
                ? $"{(_here.Paths.Probe(second.Binding.Texts(second.Binding.Values.Keys.First())[0]) == PathKind.Folder ? "folder" : "file")} {analysis.Typed} here: {runnerUp.Text}"
                : $"{runnerUp.Text}   (runner-up)");
        }

        if (analysis.Reason == ChooserReason.SearchIndex || (analysis.Top is null && analysis.Enter == EnterAction.None))
        {
            lines.Add("Start the line with ? to ask the assistant.");
        }

        return lines;
    }

    /// <summary><c>▸ Delete · folder bin (C:\src\app\bin) · Modifies · Undoable · Preview</c>, in the user's words with
    /// the defaults beside renamed ones (§4.8).</summary>
    private string StripLine(Binding binding)
    {
        CommandDescriptor command = binding.Command;
        string head = WithDefault(_vocabulary.Word(command, true), command.Word);
        if (command.Kind is not null)
        {
            head += " " + WithDefault(_vocabulary.Kind(command, true)!, command.Kind);
        }

        var parts = new List<string> { head };
        foreach (ParameterDescriptor parameter in command.Parameters.Where(p => !p.IsOptionLike && binding.Values.ContainsKey(p)).OrderBy(p => p.Position ?? int.MaxValue))
        {
            string values = string.Join(", ", binding.Texts(parameter).Select(v => Describe(parameter, v)));
            parts.Add(parameter.Role is { } role ? $"{_vocabulary.RoleWord(role, true)} {values}" : values);
        }

        foreach (ParameterDescriptor option in command.Parameters.Where(p => p.IsOptionLike && binding.Values.ContainsKey(p)))
        {
            string word = _vocabulary.Option(option, true);
            word = option.RaisesTo > command.Safety ? WithDefault(word, _vocabulary.Option(option, false)) : word;
            parts.Add(binding.Values[option] is bool ? word : $"{word} {binding.Text(option)}");
        }

        Safety safety = binding.Safety;
        parts.Add(safety.ToString());
        if (safety != Safety.ReadOnly)
        {
            parts.Add(command.Reversible != Reversible.Never && safety != Safety.Destructive ? "Undoable" : "Can't be undone");
        }

        if (command.Safety != Safety.ReadOnly)
        {
            parts.Add(binding.Preview ? "Preview only" : "Preview");
        }

        return "▸ " + string.Join(" · ", parts);
    }

    /// <summary><c>▸ Undo · #12 Copy src ToHere (3 steps) · Modifies · Preview</c>: the target and what it reverses
    /// (AQ-83). Notes go to <paramref name="notes"/>: nothing to undo, or that Enter asks first.</summary>
    private string UndoStripLine(Binding binding, List<string> notes)
    {
        CommandDescriptor command = binding.Command;
        var parts = new List<string> { WithDefault(_vocabulary.Word(command, true), command.Word) };
        string? reference = command.Parameters.FirstOrDefault(p => p.ValueType == typeof(BlockRef)) is { } target ? binding.Text(target) : null;
        int? number = reference is not null && reference.StartsWith('#') && int.TryParse(reference.AsSpan(1), System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : null;
        UndoTargetInfo? info = reference is null ? _here.Undo.Latest : number is int id ? _here.Undo.ForBlock(id) : null;
        if (info is not null)
        {
            parts.Add($"#{info.BlockNumber} {info.Text} ({info.Steps} {(info.Steps == 1 ? "step" : "steps")})");
            if (info.Undone)
            {
                notes.Add($"#{info.BlockNumber} is already undone");
            }
            else if (!info.ThisRun)
            {
                notes.Add($"#{info.BlockNumber} is from an earlier session: Enter asks first.");
            }
            else if (!info.IsNewestBlock)
            {
                string newer = info.NewerBlocks.Count == 0 ? string.Empty
                    : " Newer blocks stay as they are: " + string.Join(", ", info.NewerBlocks.Take(5).Select(b => "#" + b))
                        + (info.NewerBlocks.Count > 5 ? ", …" : string.Empty);
                notes.Add($"#{info.BlockNumber} isn't the newest block: Enter asks first.{newer}");
            }
        }
        else
        {
            if (reference is not null)
            {
                parts.Add(reference);
            }

            notes.Add(reference is null ? "Nothing to undo in this Console" : $"{reference} has nothing to undo");
        }

        parts.Add(binding.Safety.ToString());
        parts.Add(binding.Preview ? "Preview only" : "Preview");
        return "▸ " + string.Join(" · ", parts);
    }

    /// <summary>For a path the command recycles: a share or a path of 260 characters or more may be deleted for good
    /// (§3.6). Lexical only; Enter stays as it is, and the runner checks (build plan 5.10 question 1).</summary>
    private string? RecycleNote(Binding binding)
    {
        foreach (ParameterDescriptor parameter in binding.Command.Parameters.Where(p => p.Recycles && binding.Values.ContainsKey(p)))
        {
            foreach (string value in binding.Texts(parameter))
            {
                string full = WindowsPath.Full(_here.Folder, _binder.Locate(value) ?? value);
                if (full.StartsWith(@"\\", StringComparison.Ordinal))
                {
                    string[] parts = full[2..].Split('\\', StringSplitOptions.RemoveEmptyEntries);
                    return $"May be permanent: \\\\{string.Join('\\', parts.Take(2))} has no Recycle Bin";
                }

                if (full.Length >= 260)
                {
                    return "May be permanent: the path is 260 characters or longer";
                }
            }
        }

        return null;
    }

    private static string WithDefault(string word, string defaultWord) =>
        string.Equals(word, defaultWord, StringComparison.Ordinal) ? word : $"{word} (default: {defaultWord})";

    /// <summary>A bound value with what it resolves to: <c>folder bin (C:\src\app\bin)</c>, <c>Here (C:\src\app)</c>,
    /// <c>Last (#12, 14 files)</c>.</summary>
    private string Describe(ParameterDescriptor parameter, string value)
    {
        switch (Binder.TakesSpecialWords(parameter) ? SpecialWords.Find(value) : null)
        {
            case "Here":
                return $"Here ({_here.Folder})";
            case "Home":
                return $"Home ({_here.Home})";
            case "Last":
                return _here.Blocks.Last is { } last
                    ? $"Last (#{last.Id}, {last.ItemCount} {(last.ItemType == "FileEntry" ? "files" : "items")})"
                    : "Last (nothing yet)";
            case "Desktop" or "Downloads" when _here.KnownFolders.TryGetValue(value, out string? known):
                return $"{value} ({known})";
            case { } special:
                return special;
        }

        if (parameter.Values?.Shape is not ValueShape.Path || _binder.Locate(value) is not { } path)
        {
            return value;
        }

        // Home\src always shows where it is, also before it exists (D-078); %NAME% was expanded while binding, so the
        // value is already the expanded one.
        string kind = _here.Paths.Probe(path) switch
        {
            PathKind.Folder => "folder ",
            PathKind.File => "file ",
            _ => string.Empty,
        };
        bool located = !string.Equals(path, value, StringComparison.Ordinal);
        string full = WindowsPath.Full(_here.Folder, path);
        return (kind.Length > 0 || located) && !string.Equals(full, value, StringComparison.OrdinalIgnoreCase) ? $"{kind}{value} ({full})" : kind + value;
    }
}
