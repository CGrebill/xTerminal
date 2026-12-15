using XTerminal.Extensibility;
using static XTerminal.Core.Tests.Processes.PipelineHarness;

namespace XTerminal.Core.Tests.Processes;

public sealed class RecordedRunTests
{
    private static OutputChunk Line(OutputStream stream, string text) => new(stream, OutputChunkKind.Line, text);

    private static OutputChunk Partial(OutputStream stream, string text) => new(stream, OutputChunkKind.Partial, text);

    [Fact]
    public void Dotnet_build()
    {
        Recordings.Recording r = Recordings.DotnetBuild;
        const OutputStream s = OutputStream.Stdout;

        Assert.Equal(
        [
            Line(s, "  Determining projects to restore..."),
            Line(s, @"  Restored C:\src\app\App.csproj (in 112 ms)."),
            Line(s, @"App succeeded (1.2s) → bin\App.dll"),
            Line(s, string.Empty),
            Line(s, "Build succeeded in 2.1s"),
        ], Feed(r.Bytes, r.Bytes.Length));
        Assert.Equal(5, LinesForEveryReadSize(r.Bytes).Count);
    }

    [Fact]
    public void Dotnet_build_progress_shows_as_the_open_line()
    {
        Recordings.Recording r = Recordings.DotnetBuild;
        int cut = Array.IndexOf(r.Bytes, (byte)'5', 100);

        List<OutputChunk> chunks = Feed(r.Bytes[..(cut + 3)], cut + 3);

        Assert.Equal(Partial(OutputStream.Stdout, "App Building 55%"), chunks.Last(c => c.Kind == OutputChunkKind.Partial));
    }

    [Fact]
    public void Npm_install_spinner()
    {
        Recordings.Recording r = Recordings.NpmInstall;
        const OutputStream s = OutputStream.Stdout;

        // Cursor moves are stripped, never interpreted (D-044): the spinner's frames stay side by side.
        Assert.Equal(
        [
            Line(s, "⠙⠹⠸"),
            Line(s, "added 1 package, and audited 2 packages in 640ms"),
            Line(s, string.Empty),
            Line(s, "found 0 vulnerabilities"),
        ], Feed(r.Bytes, r.Bytes.Length));
        LinesForEveryReadSize(r.Bytes);
    }

    [Fact]
    public void Git_clone_progress_on_stderr()
    {
        Recordings.Recording r = Recordings.GitClone;
        const OutputStream s = OutputStream.Stderr;

        Assert.Equal(
        [
            Line(s, "Cloning into 'app'..."),
            Line(s, "remote: Enumerating objects: 120, done."),
            Line(s, "Receiving objects: 100% (120/120), 48.00 KiB | 1.2 MiB/s, done."),
            Line(s, "Resolving deltas: 100% (40/40), done."),
        ], Feed(r.Bytes, r.Bytes.Length, s));
        LinesForEveryReadSize(r.Bytes);
    }

    [Fact]
    public void Password_prompt()
    {
        Recordings.Recording r = Recordings.PasswordPrompt;
        var pipeline = new Core.Processes.OutputPipeline(OutputStream.Stdout, null, 437, 1000);
        var chunks = new List<OutputChunk>();

        pipeline.Feed(r.Bytes, chunks);

        Assert.Equal([Partial(OutputStream.Stdout, "Password: ")], chunks);
    }

    [Fact]
    public void Cmd_dir_in_oem_850()
    {
        Recordings.Recording r = Recordings.CmdDir;

        Assert.Equal(
        [
            " Volume in drive C has no label.",
            @" Directory of C:\src\café",
            string.Empty,
            "05/01/2026  09:00    <DIR>          .",
            "05/01/2026  09:00               120 résumé.txt",
        ], LinesForEveryReadSize(r.Bytes, codePage: r.CodePage));
    }
}
