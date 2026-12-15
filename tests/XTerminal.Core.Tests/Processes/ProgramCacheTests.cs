using XTerminal.Core.Language;
using XTerminal.Core.Processes;
using XTerminal.Core.Tests.Fakes;

namespace XTerminal.Core.Tests.Processes;

public sealed class ProgramCacheTests
{
    private static readonly Dictionary<string, string> Environment = new() { ["PATH"] = @"C:\Tools", ["PATHEXT"] = ".EXE;.CMD" };

    [Fact]
    public async Task Program_cache_states()
    {
        InMemoryFileSystem files = new InMemoryFileSystem().AddEntries(@"C:\Tools", "git.exe", "npm.cmd");
        var gate = new TaskCompletionSource();
        files.BeforeList = (_, ct) => new ValueTask(gate.Task.WaitAsync(ct));
        var time = new ManualTimeProvider();
        var cache = new ProgramCache(files, Environment, time, TimeSpan.FromSeconds(30));
        int changes = 0;
        cache.Changed += (_, _) => Interlocked.Increment(ref changes);

        Assert.Equal(Existence.Unknown, cache.IsOnPath("git"));
        gate.SetResult();
        await cache.Ready.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(1, changes);
        Assert.Equal(Existence.Yes, cache.IsOnPath("git"));
        Assert.Equal(Existence.Yes, cache.IsOnPath("npm"));
        Assert.Equal(Existence.Yes, cache.IsOnPath("git.exe"));
        Assert.Equal(Existence.No, cache.IsOnPath("node"));
        Assert.Equal(Existence.No, cache.IsOnPath(@".\build.cmd"));

        // A tool installed later: a No older than the recheck time lists PATH again.
        files.AddEntries(@"C:\Tools", "node.exe");
        Assert.Equal(Existence.No, cache.IsOnPath("node"));
        time.Advance(TimeSpan.FromSeconds(31));
        Assert.Equal(Existence.No, cache.IsOnPath("node"));
        await cache.Listing.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(Existence.Yes, cache.IsOnPath("node"));
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task Resolution_reads_the_disk_even_when_the_cache_is_stale()
    {
        InMemoryFileSystem files = new InMemoryFileSystem().AddEntries(@"C:\Tools", "git.exe");
        var cache = new ProgramCache(files, Environment, new ManualTimeProvider(), TimeSpan.FromSeconds(30));
        await cache.Ready.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        files.AddEntries(@"C:\Tools", "dotnet.exe");

        IReadOnlyList<string> found = await new ProgramResolver(files).FindAsync("dotnet", @"C:\src", Environment, TestContext.Current.CancellationToken);

        Assert.Equal(Existence.No, cache.IsOnPath("dotnet"));
        Assert.Equal([@"C:\Tools\dotnet.exe"], found);
    }
}
