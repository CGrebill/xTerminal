using System.Security.Cryptography;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Extensibility;
using XTerminal.Modules.Files;

namespace XTerminal.Platform.Windows.Tests;

/// <summary>The Windows adapters against the real shell, Recycle Bin and Restart Manager (build plan 5.7). Every test
/// skips off Windows. Each uses its own folder under %TEMP% and purges what it put in the bin.</summary>
public sealed class WindowsAdapterTests
{
    private const string _windowsOnly = "The Recycle Bin, the shell and the Restart Manager are Windows features.";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Recycle_and_restore_file_and_folder()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        using var temp = new TempFolder();
        var bin = new WindowsRecycleBin();
        string file = temp.File("note.txt", 4096);
        string folder = temp.Folder("assets");
        string inner = temp.File(@"assets\logo.bin", 1000);
        byte[] fileHash = Hash(file);
        byte[] innerHash = Hash(inner);

        RecycleCheck check = await bin.CanRecycleAsync(file, 4096, Token);
        Assert.SkipUnless(check.CanRecycle, $"This volume has no Recycle Bin xTerminal can use: {check.Reason}");

        foreach ((string path, string probe, byte[] hash) in new[] { (file, file, fileHash), (folder, inner, innerHash) })
        {
            temp.Recycled(path);
            RecycleOutcome outcome = await bin.RecycleAsync(path, Token);

            Assert.Equal(DeleteOutcome.Recycled, outcome.Outcome);
            Assert.NotNull(outcome.Record);
            Assert.False(File.Exists(path) || Directory.Exists(path));
            Assert.True(File.Exists(outcome.Record));
            Assert.True(WindowsRecycleBin.SamePath(path, WindowsRecycleBin.Read(outcome.Record)?.OriginalPath ?? string.Empty));

            UndoCheck restore = await bin.CanRestoreAsync(outcome.Record, path, Token);
            Assert.True(restore.CanUndo, restore.Reason);
            await bin.RestoreAsync(outcome.Record, path, Token);

            Assert.Equal(hash, Hash(probe));
            Assert.False(File.Exists(outcome.Record));
            Assert.False((await bin.CanRestoreAsync(outcome.Record, path, Token)).CanUndo);
        }
    }

    [Fact]
    public async Task Prediction_matches_the_shell()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        using var temp = new TempFolder();
        var bin = new WindowsRecycleBin();
        string file = temp.File("small.txt", 10);

        RecycleCheck check = await bin.CanRecycleAsync(file, 10, Token);
        Assert.SkipUnless(check.CanRecycle, $"Predicted permanent here: {check.Reason}");
        temp.Recycled(file);
        RecycleOutcome outcome = await bin.RecycleAsync(file, Token);

        // The outcome is read back from $Recycle.Bin: the record is there and names the file.
        BinItem item = Assert.Single(WindowsRecycleBin.Find(file));
        Assert.Equal(DeleteOutcome.Recycled, outcome.Outcome);
        Assert.Equal(item.InfoPath, outcome.Record, StringComparer.OrdinalIgnoreCase);
        Assert.True(File.Exists(item.DataPath));
    }

    [Fact]
    public async Task Long_path_is_predicted_permanent()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        using var temp = new TempFolder();
        string deep = temp.Folder(new string('a', 100) + @"\" + new string('b', 100));
        string name = new('c', 275 - deep.Length - 1);
        string file = temp.File(Path.GetRelativePath(temp.Root, Path.Combine(deep, name)), 10);
        Assert.Equal(275, file.Length);

        RecycleCheck check = await new WindowsRecycleBin().CanRecycleAsync(file, 10, Token);
        Assert.False(check.CanRecycle);
        Assert.Contains("260", check.Reason, StringComparison.Ordinal);

        // Through a real host: Enter runs it, the classifier raises it to Destructive, and it waits for a yes.
        using CommandHost host = CommandHost.CreateBuilder()
            .UseFileQueries(new PhysicalFileQueries())
            .UseFileOperations(new PhysicalFileOperations())
            .UseRecycleBin(new WindowsRecycleBin())
            .UseFileErrorExplainer(new WindowsFileErrorExplainer())
            .UseHome(temp.Root)
            .UseEnvironment(new Dictionary<string, string>())
            .AddModule(new FilesModule())
            .Build();
        ISession session = host.CreateSession("app", deep);
        await session.Ready.WaitAsync(Token);
        Interpretation line = host.Language.Interpret($"Delete {name}", session.CreateParseContext());
        Assert.Equal(EnterAction.Run, line.Enter);
        Assert.Contains(line.Strip, s => s.Contains("May be permanent", StringComparison.Ordinal));

        IBlock block = session.Start(line.Top!, $"Delete {name}", Invoker.User);
        BlockPrompt prompt = await PromptAsync(block);
        Assert.Equal(BlockState.AwaitingApproval, block.State);
        Assert.Equal(Safety.Destructive, block.EffectiveSafety);
        Assert.Equal(Safety.Destructive, prompt.Safety);
        Assert.True(prompt.Answer(true));
        await block.Completion.WaitAsync(TimeSpan.FromSeconds(30), Token);

        Assert.True(block.State is BlockState.Succeeded or BlockState.Warnings, string.Join("\n", block.Items.Slice(0, 10)));
        Assert.False(File.Exists(file));
        Assert.Empty(host.Journal.Find("app", block.Number)?.Steps ?? []);
    }

    [Fact]
    public void Missing_I_record_is_reported_permanent()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        using var temp = new TempFolder();
        string never = Path.Combine(temp.Root, "never-deleted.txt");

        string? record = WindowsRecycleBin.FindRecord(never, new HashSet<string>(), DateTime.UtcNow);
        RecycleOutcome outcome = WindowsRecycleBin.Outcome(record);

        Assert.Null(record);
        Assert.Equal(DeleteOutcome.DeletedPermanently, outcome.Outcome);
        Assert.Null(outcome.Record);
    }

    [Fact]
    public void Sharing_violation_names_the_process()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        using var temp = new TempFolder();
        string file = temp.File("held.txt", 10);
        IOException failure;
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            failure = Assert.ThrowsAny<IOException>(() => File.Delete(file));
            CommandException explained = new WindowsFileErrorExplainer().Explain(failure, file, FileVerb.Delete);

            Assert.Equal("files.in-use", explained.Code);
            Assert.Contains($"(process {Environment.ProcessId})", explained.Hint, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Read_only_file_is_explained()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        using var temp = new TempFolder();
        string file = temp.File("locked.txt", 10);
        File.SetAttributes(file, FileAttributes.ReadOnly);
        try
        {
            UnauthorizedAccessException failure = Assert.Throws<UnauthorizedAccessException>(() => File.Delete(file));
            CommandException explained = new WindowsFileErrorExplainer().Explain(failure, file, FileVerb.Delete);

            Assert.Equal("files.read-only", explained.Code);
        }
        finally
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
    }

    [Fact]
    public void Reserved_name_is_explained()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        using var temp = new TempFolder();

        CommandException explained = new WindowsFileErrorExplainer()
            .Explain(new IOException("The parameter is incorrect."), Path.Combine(temp.Root, "CON"), FileVerb.Create);

        Assert.Equal("files.reserved-name", explained.Code);
        Assert.Contains("CON", explained.Message, StringComparison.Ordinal);
    }

    private static byte[] Hash(string file) => SHA256.HashData(File.ReadAllBytes(file));

    /// <summary>Waits until the block opens a prompt.</summary>
    private static async Task<BlockPrompt> PromptAsync(IBlock block)
    {
        var opened = new TaskCompletionSource<BlockPrompt>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged(object? sender, EventArgs e)
        {
            if (block.Prompt is { } prompt)
            {
                opened.TrySetResult(prompt);
            }
        }

        block.PromptChanged += OnChanged;
        try
        {
            OnChanged(block, EventArgs.Empty);
            Task done = await Task.WhenAny(opened.Task, block.Completion).WaitAsync(TimeSpan.FromSeconds(30), Token);
            return done == opened.Task
                ? await opened.Task
                : throw new InvalidOperationException($"#{block.Number} ended {block.State} without asking: {block.Summary}");
        }
        finally
        {
            block.PromptChanged -= OnChanged;
        }
    }

    /// <summary>A folder of its own under %TEMP%. Disposing deletes it and purges from the bin what the test recycled.</summary>
    private sealed class TempFolder : IDisposable
    {
        private readonly List<string> _recycled = [];

        public TempFolder()
        {
            Root = Path.Combine(Path.GetTempPath(), "xt-win-" + Guid.NewGuid().ToString("N")[..12]);
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public string File(string relative, int size)
        {
            string path = Path.Combine(Root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            System.IO.File.WriteAllBytes(path, RandomNumberGenerator.GetBytes(size));
            return path;
        }

        public string Folder(string relative) => Directory.CreateDirectory(Path.Combine(Root, relative)).FullName;

        /// <summary>Notes a path the test sends to the bin, so the bin item is purged at the end.</summary>
        public void Recycled(string path) => _recycled.Add(path);

        public void Dispose()
        {
            foreach (BinItem item in _recycled.SelectMany(WindowsRecycleBin.Find))
            {
                WindowsRecycleBin.Purge(item);
            }

            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }
}
