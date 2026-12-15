using XTerminal.Core.Processes;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Processes;

public sealed class ProgramResolutionTests
{
    private const string _here = @"C:\src\app";

    private static readonly Dictionary<string, string> Environment = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PATH"] = @"C:\Tools;;relative\bin;C:\Windows\System32;C:\More",
        ["PATHEXT"] = ".COM;.EXE;.BAT;.CMD",
        ["SystemRoot"] = @"C:\Windows",
        ["ComSpec"] = @"C:\Windows\System32\cmd.exe",
    };

    private static InMemoryFileSystem Files() => new InMemoryFileSystem()
        .AddEntries(@"C:\Tools", "git.exe", "npm.cmd", "tool.bat", "both.cmd")
        .AddEntries(@"C:\Windows\System32", "where.exe", "cmd.exe", @"WindowsPowerShell\v1.0\powershell.exe")
        .AddEntries(@"C:\More", "git.exe", "both.exe", "pwsh.exe")
        .AddEntries(@"C:\relative\bin", "hidden.exe")
        .AddEntries(_here, "build.cmd", "setup.exe", "deploy.ps1", "README.md", "local.cmd", @"tools\", @"tools\make.bat", "run");

    private static ProgramResolver Resolver(InMemoryFileSystem? files = null) => new(files ?? Files());

    private static ValueTask<IReadOnlyList<string>> FindAsync(string program, IReadOnlyDictionary<string, string>? environment = null) =>
        Resolver().FindAsync(program, _here, environment ?? Environment, TestContext.Current.CancellationToken);

    private static ValueTask<ResolvedProgram> ResolveAsync(string program, string[]? arguments = null, string here = _here, InMemoryFileSystem? files = null) =>
        Resolver(files).ResolveAsync(program, arguments ?? [], here, Environment, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("git", new[] { @"C:\Tools\git.exe", @"C:\More\git.exe" })]
    [InlineData("npm", new[] { @"C:\Tools\npm.cmd" })]
    [InlineData("where.exe", new[] { @"C:\Windows\System32\where.exe" })]
    [InlineData("both", new[] { @"C:\Tools\both.cmd", @"C:\More\both.exe" })]
    [InlineData("hidden", new string[0])]
    [InlineData("local", new string[0])]
    [InlineData(@".\build.cmd", new[] { @"C:\src\app\build.cmd" })]
    [InlineData(@".\build", new[] { @"C:\src\app\build.cmd" })]
    [InlineData(@"tools\make", new[] { @"C:\src\app\tools\make.bat" })]
    [InlineData(@".\missing.cmd", new string[0])]
    public async Task Program_resolution_finds_in_search_order(string program, string[] expected) =>
        Assert.Equal(expected, await FindAsync(program));

    [Fact]
    public async Task Path_extensions_follow_pathext_order()
    {
        var environment = new Dictionary<string, string>(Environment, StringComparer.OrdinalIgnoreCase) { ["PATHEXT"] = ".EXE;.CMD" };

        Assert.Equal([@"C:\More\both.exe"], (await FindAsync("both", environment)).Where(p => p.StartsWith(@"C:\More", StringComparison.Ordinal)));
        Assert.Equal(@"C:\Tools\both.cmd", (await FindAsync("both", environment))[0]);
    }

    [Fact]
    public async Task An_exe_gets_its_argument_list()
    {
        ResolvedProgram resolved = await ResolveAsync("git", ["status", "a b"]);

        Assert.Equal(@"C:\Tools\git.exe", resolved.FileName);
        Assert.Equal(["status", "a b"], resolved.ArgumentList);
        Assert.Null(resolved.RawArguments);
        Assert.Equal("git.exe status \"a b\"", resolved.Display);
    }

    [Fact]
    public async Task A_batch_file_runs_through_comspec_with_the_batch_rule()
    {
        ResolvedProgram resolved = await ResolveAsync("npm", ["install", "is-number@^7"]);

        Assert.Equal(@"C:\Windows\System32\cmd.exe", resolved.FileName);
        Assert.Empty(resolved.ArgumentList);
        Assert.Equal("/e:ON /v:OFF /d /c \"\"C:\\Tools\\npm.cmd\" install \"is-number@^7\"\"", resolved.RawArguments);
    }

    [Fact]
    public async Task A_script_runs_through_pwsh_else_windows_powershell()
    {
        ResolvedProgram withPwsh = await ResolveAsync(@".\deploy.ps1", ["Release"]);
        InMemoryFileSystem noPwsh = Files();
        noPwsh.Detach(@"C:\More\pwsh.exe");
        ResolvedProgram withoutPwsh = await ResolveAsync(@".\deploy.ps1", ["Release"], files: noPwsh);

        Assert.Equal(@"C:\More\pwsh.exe", withPwsh.FileName);
        Assert.Equal(["-NoProfile", "-File", @"C:\src\app\deploy.ps1", "Release"], withPwsh.ArgumentList);
        Assert.Equal(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", withoutPwsh.FileName);
    }

    [Fact]
    public async Task A_bare_word_never_runs_from_here_and_the_hint_names_it()
    {
        CommandException e = await Assert.ThrowsAsync<CommandException>(async () => await ResolveAsync("local"));

        Assert.Equal("core.program-not-found", e.Code);
        Assert.Equal("local isn't on PATH.", e.Message);
        Assert.Contains(@"`Run .\local.cmd`", e.Hint, StringComparison.Ordinal);
        Assert.Equal([@"Run .\local.cmd"], e.Suggestions);
    }

    [Fact]
    public async Task A_missing_path_is_not_found()
    {
        CommandException e = await Assert.ThrowsAsync<CommandException>(async () => await ResolveAsync(@".\missing.cmd"));

        Assert.Equal("core.program-not-found", e.Code);
        Assert.Null(e.Hint);
    }

    [Fact]
    public async Task A_document_is_not_a_program()
    {
        CommandException e = await Assert.ThrowsAsync<CommandException>(async () => await ResolveAsync(@".\README.md"));

        Assert.Equal("core.not-a-program", e.Code);
        Assert.Contains("Open", e.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_windowed_program_is_refused_until_separate_windows_arrive()
    {
        InMemoryFileSystem files = Files().AddBytes(@"C:\Tools\notepad.exe", PeHeader(subsystem: 2)).AddBytes(@"C:\Tools\console.exe", PeHeader(subsystem: 3));

        CommandException e = await Assert.ThrowsAsync<CommandException>(async () => await ResolveAsync("notepad", [@"README.md"], files: files));
        ResolvedProgram console = await ResolveAsync("console", files: files);

        Assert.Equal("core.windowed-program", e.Code);
        Assert.Equal(@"To open .\README.md in its default app: `Open .\README.md`", e.Hint);
        Assert.Equal(@"C:\Tools\console.exe", console.FileName);
    }

    [Fact]
    public void A_short_or_foreign_header_is_not_windowed()
    {
        Assert.False(ProgramResolver.IsGuiSubsystem([]));
        Assert.False(ProgramResolver.IsGuiSubsystem("MZ"u8));
        Assert.True(ProgramResolver.IsGuiSubsystem(PeHeader(2)));
        Assert.False(ProgramResolver.IsGuiSubsystem(PeHeader(3)));
    }

    [Theory]
    [InlineData(0x7FFFFFF0)]
    [InlineData(int.MaxValue)]
    [InlineData(-4)]
    [InlineData(512 - 93)]
    public void A_corrupt_header_offset_is_not_windowed(int offset)
    {
        // A huge e_lfanew must not overflow the bound check and throw (a corrupt .exe on PATH still runs).
        byte[] header = PeHeader(2);
        BitConverter.TryWriteBytes(header.AsSpan(0x3C), offset);

        Assert.False(ProgramResolver.IsGuiSubsystem(header));
    }

    [Fact]
    public async Task A_batch_file_in_a_network_folder_is_refused()
    {
        InMemoryFileSystem files = Files().AddEntries(@"\\server\share\app", "build.cmd");

        CommandException e = await Assert.ThrowsAsync<CommandException>(async () =>
            await ResolveAsync(@".\build.cmd", here: @"\\server\share\app", files: files));

        Assert.Equal("core.unc-batch", e.Code);
    }

    [Fact]
    public void The_environment_adds_no_color_after_the_spec()
    {
        var session = new Dictionary<string, string> { ["PATH"] = @"C:\Tools", ["GONE"] = "x", ["KEEP"] = "1" };

        IReadOnlyDictionary<string, string> built = ProcessEnvironment.Build(session, new Dictionary<string, string?> { ["GONE"] = null, ["NEW"] = "2" });

        Assert.Equal(@"C:\Tools", built["PATH"]);
        Assert.False(built.ContainsKey("GONE"));
        Assert.Equal("2", built["NEW"]);
        Assert.Equal("1", built["NO_COLOR"]);
    }

    /// <summary>A minimal PE header: MZ, the offset at 0x3C, PE\0\0, then the optional header's subsystem.</summary>
    internal static byte[] PeHeader(ushort subsystem)
    {
        byte[] header = new byte[512];
        header[0] = (byte)'M';
        header[1] = (byte)'Z';
        const int pe = 0x80;
        BitConverter.TryWriteBytes(header.AsSpan(0x3C), pe);
        "PE\0\0"u8.CopyTo(header.AsSpan(pe));
        BitConverter.TryWriteBytes(header.AsSpan(pe + 24 + 68), subsystem);
        return header;
    }
}
