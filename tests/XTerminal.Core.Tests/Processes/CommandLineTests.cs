using XTerminal.Core.Language;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Processes;

public sealed class CommandLineTests
{
    /// <summary>The S-02 set of the WinProcess spike, with the spike's exact cmd.exe line for each (D-083 item 1).</summary>
    [Theory]
    [InlineData("pkg@^1", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"pkg@^1\"\"")]
    [InlineData("react@^18", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"react@^18\"\"")]
    [InlineData("a b", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"a b\"\"")]
    [InlineData("say \"hi\"", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"say \"\"hi\"\"\"\"")]
    [InlineData("100%", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"100%%cd:~,%\"\"")]
    [InlineData("%PATH%", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"%%cd:~,%PATH%%cd:~,%\"\"")]
    [InlineData("a&b", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"a&b\"\"")]
    [InlineData("a|b", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"a|b\"\"")]
    [InlineData("<x>", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"<x>\"\"")]
    [InlineData("!bang!", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"!bang!\"\"")]
    [InlineData("trail\\", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"trail\\\\\"\"")]
    [InlineData("C:\\dir with space\\", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"C:\\dir with space\\\\\"\"")]
    [InlineData("", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"\"\"")]
    [InlineData("日本語 ü", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"日本語 ü\"\"")]
    [InlineData("^caret", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"^caret\"\"")]
    [InlineData("a\"b c\"d", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"a\"\"b c\"\"d\"\"")]
    [InlineData("x,y;z=w", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"x,y;z=w\"\"")]
    [InlineData("(paren)", "/e:ON /v:OFF /d /c \"\"C:\\x\\echo-args.cmd\" \"(paren)\"\"")]
    public void Batch_command_line_round_trips(string argument, string expected) =>
        Assert.Equal(expected, BatchCommandLine.Build(@"C:\x\echo-args.cmd", [argument]));

    [Fact]
    public void Batch_command_line_matches_the_spike_for_npm() =>
        Assert.Equal("/e:ON /v:OFF /d /c \"\"C:\\x\\npm.cmd\" install \"react@^18\"\"", BatchCommandLine.Build(@"C:\x\npm.cmd", ["install", "react@^18"]));

    [Theory]
    [InlineData(@"C:\x\a.cmd", "line\nbreak")]
    [InlineData("C:\\x\\a\"b.cmd", "x")]
    [InlineData(@"C:\x\", "x")]
    public void Batch_command_line_refuses_what_cmd_cannot_receive(string script, string argument)
    {
        CommandException e = Assert.Throws<CommandException>(() => BatchCommandLine.Build(script, [argument]));

        Assert.Equal("core.argument-newline", e.Code);
    }

    private static readonly string[][] FixedCases =
    [
        ["plain"],
        [string.Empty],
        ["a b", "c"],
        ["say \"hi\""],
        ["trail\\"],
        [@"C:\dir with space\"],
        ["a\\\"b", "\\\\\""],
        ["日本語 ü", "\t", "x  y"],
    ];

    public static TheoryData<string[]> Arguments()
    {
        var data = new TheoryData<string[]>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string[] arguments)
        {
            // xunit skips a row whose arguments repeat an earlier one, so each mix is added once.
            if (seen.Add(string.Join('\0', arguments.Select(a => a.Length + ":" + a))))
            {
                data.Add(arguments);
            }
        }

        foreach (string[] fixedCase in FixedCases)
        {
            Add(fixedCase);
        }

        // Generated: every mix of the characters the rule cares about, up to four long.
        char[] alphabet = ['a', ' ', '"', '\\', '\t'];
        var random = new Random(7);
        for (int i = 0; i < 200; i++)
        {
            int count = random.Next(1, 4);
            Add([.. Enumerable.Range(0, count).Select(_ => new string([.. Enumerable.Range(0, random.Next(0, 5)).Select(_ => alphabet[random.Next(alphabet.Length)])]))]);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Arguments))]
    public void Windows_command_line_join_round_trips(string[] arguments) =>
        Assert.Equal(arguments, Argv.Split(WindowsCommandLine.Join(arguments)));
}
