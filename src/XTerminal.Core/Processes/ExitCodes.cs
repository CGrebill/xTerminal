using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Core.Processes;

/// <summary>What one exit code means for a program (OP-15).</summary>
/// <param name="Outcome">Succeeded, Warnings or Failed.</param>
/// <param name="Label">What it means in words, or null.</param>
public sealed record ExitCodeMeaning(ProcessOutcome Outcome, string? Label);

/// <summary>A program's profile (§7.5): in S4 only its exit codes; routing, encodings and the rest arrive with
/// <c>programs.json</c> (S5).</summary>
public interface IProgramProfile
{
    /// <summary>What an exit code means, or null for the default (0 succeeded, anything else failed).</summary>
    /// <param name="exitCode">The exit code.</param>
    ExitCodeMeaning? ExitCode(int exitCode);
}

/// <summary>The program profiles (§7.5).</summary>
public interface IProgramProfiles
{
    /// <summary>The profile of a program, by its full path or name.</summary>
    /// <param name="programPath">The program.</param>
    IProgramProfile Find(string programPath);
}

/// <summary>The profiles S4 ships until <c>programs.json</c> replaces them (S5): one <c>exitCodes</c> entry, robocopy's.</summary>
public sealed class BuiltInProgramProfiles : IProgramProfiles
{
    private static readonly IProgramProfile Default = new Profile(_ => null);

    private static readonly IProgramProfile Robocopy = new Profile(code => code switch
    {
        0 => new(ProcessOutcome.Succeeded, "No files copied"),
        1 => new(ProcessOutcome.Succeeded, "Files copied"),
        2 => new(ProcessOutcome.Succeeded, "Extra files found"),
        3 => new(ProcessOutcome.Succeeded, "Files copied, extra files found"),
        >= 4 and <= 7 => new(ProcessOutcome.Warnings, "Mismatches found"),
        >= 8 => new(ProcessOutcome.Failed, "Some copies failed"),
        _ => null,
    });

    /// <inheritdoc/>
    public IProgramProfile Find(string programPath)
    {
        ArgumentNullException.ThrowIfNull(programPath);
        string name = programPath[(programPath.LastIndexOfAny(['\\', '/']) + 1)..];
        int dot = name.LastIndexOf('.');
        string stem = dot > 0 ? name[..dot] : name;
        return string.Equals(stem, "robocopy", StringComparison.OrdinalIgnoreCase) ? Robocopy : Default;
    }

    private sealed class Profile(Func<int, ExitCodeMeaning?> meaning) : IProgramProfile
    {
        public ExitCodeMeaning? ExitCode(int exitCode) => meaning(exitCode);
    }
}

/// <summary>Exit codes in words (OP-15, §7.3): the profile's meaning, else 0 succeeded and anything else failed; Windows
/// status codes get a label for every program and show in hex.</summary>
public static class ExitCodes
{
    private static readonly Dictionary<uint, string> StatusLabels = new()
    {
        [0xC0000005] = "Crashed (access violation)",
        [0xC00000FD] = "Crashed (stack overflow)",
        [0xC0000409] = "Crashed (fail-fast)",
        [0xC0000135] = "A DLL it needs wasn't found",
        [0xC0000142] = "Couldn't start (DLL initialisation failed)",
        [0xC000013A] = "Interrupted by Ctrl+C",
    };

    /// <summary>What an exit code means.</summary>
    /// <param name="profile">The program's profile.</param>
    /// <param name="exitCode">The exit code.</param>
    public static ExitCodeMeaning Describe(IProgramProfile profile, int exitCode)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.ExitCode(exitCode) is { } meaning)
        {
            return meaning;
        }

        if (exitCode == 0)
        {
            return new(ProcessOutcome.Succeeded, null);
        }

        return new(ProcessOutcome.Failed, StatusLabels.TryGetValue(unchecked((uint)exitCode), out string? label) ? label : null);
    }

    /// <summary>The exit code as the block shows it: decimal, or hex for a Windows status or exception code
    /// (<c>0xC0000005</c>, <c>0xE0434352</c>). A small negative code such as -1 stays decimal.</summary>
    /// <param name="exitCode">The exit code.</param>
    public static string Format(int exitCode) =>
        unchecked((uint)exitCode) is >= 0xC0000000 and <= 0xEFFFFFFF
            ? "0x" + unchecked((uint)exitCode).ToString("X8", CultureInfo.InvariantCulture)
            : exitCode.ToString(CultureInfo.InvariantCulture);
}

/// <summary>The <c>NN%</c> progress detector (OP-15): a line rewritten by CR whose text ends in a number from 0 to 100
/// followed by <c>%</c>.</summary>
public static class PercentProgress
{
    /// <summary>The percentage at the end of the text, or null.</summary>
    /// <param name="text">The open line.</param>
    public static int? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        ReadOnlySpan<char> line = text.AsSpan().TrimEnd();
        if (line.IsEmpty || line[^1] != '%')
        {
            return null;
        }

        line = line[..^1].TrimEnd();
        int end = line.Length;
        int start = end;
        while (start > 0 && (char.IsAsciiDigit(line[start - 1]) || line[start - 1] == '.'))
        {
            start--;
        }

        ReadOnlySpan<char> number = line[start..end];
        if (number.IsEmpty || number[0] == '.' || !double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value))
        {
            return null;
        }

        return value is >= 0 and <= 100 ? (int)value : null;
    }
}
