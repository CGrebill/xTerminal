using System.Diagnostics;
using XTerminal.Core.Language;

namespace XTerminal.Core.Tests.Language;

// Parse and classify must stay well under a keystroke (architecture §4.3; roadmap M0). The time
// covers Interpret: tokenize, dispatch, bind, spellings, the Enter rule, the round-trip check of
// every candidate's text and the strip. Contexts are built once, as the shell builds the
// vocabulary snapshot once per change, not per keystroke.
public sealed class LanguagePerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public void Interpreting_a_line_takes_under_two_milliseconds_on_average()
    {
        const int Rounds = 20;
        var language = new CommandLanguage();
        (string Input, ParseContext Context)[] lines =
            [.. GoldenFile.Current.Cases.Select(c => (c.Input, LanguageTestHost.Context(c)))];

        foreach ((string input, ParseContext context) in lines)
        {
            language.Interpret(input, context);
        }

        var watch = Stopwatch.StartNew();
        for (int round = 0; round < Rounds; round++)
        {
            foreach ((string input, ParseContext context) in lines)
            {
                language.Interpret(input, context);
            }
        }

        watch.Stop();
        double average = watch.Elapsed.TotalMilliseconds / (Rounds * lines.Length);
        output.WriteLine($"{lines.Length} lines x {Rounds} rounds: {average:F3} ms per line on average");
        Assert.True(average < 2.0, $"Interpret took {average:F3} ms per line on average; the budget is 2 ms.");
    }
}
