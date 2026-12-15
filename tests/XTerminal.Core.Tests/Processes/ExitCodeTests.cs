using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Processes;

public sealed class ExitCodeTests
{
    private static readonly BuiltInProgramProfiles Profiles = new();

    [Theory]
    [InlineData(@"C:\Tools\git.exe", 0, ProcessOutcome.Succeeded, null)]
    [InlineData(@"C:\Tools\git.exe", 1, ProcessOutcome.Failed, null)]
    [InlineData(@"C:\Windows\System32\robocopy.exe", 0, ProcessOutcome.Succeeded, "No files copied")]
    [InlineData(@"C:\Windows\System32\Robocopy.EXE", 1, ProcessOutcome.Succeeded, "Files copied")]
    [InlineData(@"C:\Windows\System32\robocopy.exe", 3, ProcessOutcome.Succeeded, "Files copied, extra files found")]
    [InlineData(@"C:\Windows\System32\robocopy.exe", 5, ProcessOutcome.Warnings, "Mismatches found")]
    [InlineData(@"C:\Windows\System32\robocopy.exe", 8, ProcessOutcome.Failed, "Some copies failed")]
    [InlineData(@"C:\Windows\System32\robocopy.exe", 16, ProcessOutcome.Failed, "Some copies failed")]
    [InlineData(@"C:\Tools\app.exe", unchecked((int)0xC0000005), ProcessOutcome.Failed, "Crashed (access violation)")]
    [InlineData(@"C:\Tools\app.exe", unchecked((int)0xC000013A), ProcessOutcome.Failed, "Interrupted by Ctrl+C")]
    public void Exit_codes(string program, int code, ProcessOutcome outcome, string? label)
    {
        ExitCodeMeaning meaning = ExitCodes.Describe(Profiles.Find(program), code);

        Assert.Equal(outcome, meaning.Outcome);
        Assert.Equal(label, meaning.Label);
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(1, "1")]
    [InlineData(-1, "-1")]
    [InlineData(unchecked((int)0xC0000005), "0xC0000005")]
    [InlineData(unchecked((int)0xC000013A), "0xC000013A")]
    public void Status_codes_show_in_hex(int code, string expected) => Assert.Equal(expected, ExitCodes.Format(code));

    [Theory]
    [InlineData(" 45%", 45)]
    [InlineData("Downloading 100%", 100)]
    [InlineData("0%", 0)]
    [InlineData("101%", null)]
    [InlineData("no number", null)]
    public void Percent_parse(string text, int? expected) => Assert.Equal(expected, PercentProgress.Parse(text));
}
