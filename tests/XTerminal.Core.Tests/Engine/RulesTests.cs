using System.Buffers.Binary;
using System.Text;
using XTerminal.Core.Data;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>The pure rules of slice 2 (build plan 5.3, 5.7): Recycle Bin prediction and records, durable writes and
/// id forms in JSON.</summary>
public sealed class RulesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "xterminal-rules-" + Guid.NewGuid().ToString("N"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Theory]
    [InlineData(@"\\server\share\x", DriveKind.Fixed, true, false, null, 10, "a network share has no Recycle Bin")]
    [InlineData(@"N:\x", DriveKind.Network, true, false, null, 10, "a network drive has no Recycle Bin")]
    [InlineData(@"E:\x", DriveKind.Removable, true, false, null, 10, "a removable drive has no Recycle Bin")]
    [InlineData(@"F:\x", DriveKind.CdRom, true, false, null, 10, "a CD or DVD drive has no Recycle Bin")]
    [InlineData(@"R:\x", DriveKind.Ram, true, false, null, 10, "a RAM drive has no Recycle Bin")]
    [InlineData(@"C:\x", DriveKind.Fixed, false, false, null, 10, "the drive has no Recycle Bin")]
    [InlineData(@"C:\x", DriveKind.Fixed, true, true, null, 10, "the drive is set to delete files at once")]
    [InlineData(@"C:\x", DriveKind.Fixed, true, false, 100L, 101, "it is bigger than the Recycle Bin can hold")]
    [InlineData(@"C:\x", DriveKind.Fixed, true, false, 100L, 100, null)]
    [InlineData(@"C:\x", DriveKind.Fixed, true, false, null, 10, null)]
    public void RecyclePrediction_table(string path, DriveKind kind, bool binWorks, bool deleteAtOnce, long? capacity, long size, string? reason)
    {
        RecycleCheck check = RecyclePrediction.Decide(new VolumeFacts(@"C:\", kind, binWorks, deleteAtOnce, capacity), path, size);

        Assert.Equal(reason is null, check.CanRecycle);
        Assert.Equal(reason, check.Reason);
    }

    [Theory]
    [InlineData(259, true)]
    [InlineData(260, false)]
    public void RecyclePrediction_counts_the_path_length(int length, bool canRecycle)
    {
        string path = @"C:\" + new string('x', length - 3);

        RecycleCheck check = RecyclePrediction.Decide(new VolumeFacts(@"C:\", DriveKind.Fixed, true, false, null), path, 1);

        Assert.Equal(canRecycle, check.CanRecycle);
        Assert.Equal(canRecycle ? null : "the path is 260 characters or longer", check.Reason);
    }

    [Fact]
    public void RecycleBinRecord_parses_v1_and_v2()
    {
        const string path = @"C:\Users\Zoë\Документы\naïve 文件.txt";
        var deleted = new DateTime(2026, 12, 1, 9, 30, 0, DateTimeKind.Utc);

        // Version 2 by hand, not through the builder the fakes use: the length at 24 counts characters with the null.
        byte[] v2 = new byte[28 + ((path.Length + 1) * 2)];
        BinaryPrimitives.WriteInt64LittleEndian(v2, 2);
        BinaryPrimitives.WriteInt64LittleEndian(v2.AsSpan(8), 1234);
        BinaryPrimitives.WriteInt64LittleEndian(v2.AsSpan(16), deleted.ToFileTimeUtc());
        BinaryPrimitives.WriteInt32LittleEndian(v2.AsSpan(24), path.Length + 1);
        Encoding.Unicode.GetBytes(path).CopyTo(v2, 28);
        Assert.Equal((path, 1234L, deleted), RecycleBinRecord.Parse(v2));
        Assert.Equal(v2, RecycleBinRecord.BuildVersion2(path, 1234, deleted));

        byte[] v1 = new byte[24 + 520];
        BinaryPrimitives.WriteInt64LittleEndian(v1, 1);
        BinaryPrimitives.WriteInt64LittleEndian(v1.AsSpan(8), 99);
        BinaryPrimitives.WriteInt64LittleEndian(v1.AsSpan(16), deleted.ToFileTimeUtc());
        Encoding.Unicode.GetBytes(path).CopyTo(v1, 24);
        Assert.Equal((path, 99L, deleted), RecycleBinRecord.Parse(v1));

        Assert.Null(RecycleBinRecord.Parse(new byte[10]));
        byte[] v3 = RecycleBinRecord.BuildVersion2(path, 1, deleted);
        BinaryPrimitives.WriteInt64LittleEndian(v3, 3);
        Assert.Null(RecycleBinRecord.Parse(v3));
    }

    [Fact]
    public async Task Durable_write_keeps_a_backup()
    {
        string path = Path.Combine(_root, "state.json");

        await Durable.WriteAllTextAsync(path, "first", Token);
        await Durable.WriteAllTextAsync(path, "second", Token);

        Assert.Equal("second", await File.ReadAllTextAsync(path, Token));
        Assert.Equal("first", await File.ReadAllTextAsync(path + ".bak", Token));

        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Durable.WriteAllTextAsync(path, "third", cancelled.Token));
        Assert.Equal("second", await File.ReadAllTextAsync(path, Token));
        Assert.Equal(["state.json", "state.json.bak"], Directory.GetFiles(_root).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Physical_write_replaces_the_file_only_once_all_is_written()
    {
        Directory.CreateDirectory(_root);
        string path = Path.Combine(_root, "a.txt");
        await File.WriteAllTextAsync(path, "old content", Token);
        var operations = new PhysicalFileOperations();

        // A write that fails part-way (a full disk, a lock) leaves the file as it was, and no temporary file.
        await Assert.ThrowsAsync<IOException>(async () => await operations.WriteFileAsync(path, new FailingStream(), Token));
        Assert.Equal("old content", await File.ReadAllTextAsync(path, Token));
        Assert.Equal(["a.txt"], Directory.GetFiles(_root).Select(Path.GetFileName));

        await operations.WriteFileAsync(path, new MemoryStream(Encoding.UTF8.GetBytes("restored")), Token);
        await operations.WriteFileAsync(Path.Combine(_root, "new.txt"), new MemoryStream(Encoding.UTF8.GetBytes("new")), Token);
        Assert.Equal("restored", await File.ReadAllTextAsync(path, Token));
        Assert.Equal("new", await File.ReadAllTextAsync(Path.Combine(_root, "new.txt"), Token));
        Assert.Equal(["a.txt", "new.txt"], Directory.GetFiles(_root).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Physical_folder_move_to_another_drive_reports_not_same_device()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Drive letters exist only on Windows.");
        string folder = Path.Combine(_root, "folder");
        Directory.CreateDirectory(folder);
        char drive = char.ToUpperInvariant(Path.GetPathRoot(folder)![0]) == 'Q' ? 'R' : 'Q';

        // Directory.Move refuses another root with its own HResult before Windows sees it; the fallback needs 0x80070011.
        // The check comes before anything is touched, so the other drive needn't exist.
        IOException error = await Assert.ThrowsAsync<IOException>(async () =>
            await new PhysicalFileOperations().MoveAsync(folder, $@"{drive}:\xterminal-test\folder", Token));
        Assert.Equal(unchecked((int)0x80070011), error.HResult);
        Assert.True(Directory.Exists(folder));
        Assert.True(PhysicalFileOperations.OnOtherVolume(folder, $@"{drive}:\x"));
        Assert.False(PhysicalFileOperations.OnOtherVolume(folder, Path.Combine(_root, "other")));
    }

    [Fact]
    public async Task Durable_read_drops_a_torn_tail_and_skips_bad_lines()
    {
        string path = Path.Combine(_root, "lines.jsonl");
        Directory.CreateDirectory(_root);
        await File.WriteAllTextAsync(path, "{\"a\":1}\nnot json\n{\"b\":2}\n{\"c\":", Token);

        JsonLines lines = await Durable.ReadJsonLinesAsync(path, Token);

        Assert.Equal(["{\"a\":1}", "{\"b\":2}"], lines.Lines);
        Assert.True(lines.TornTail);
        Assert.Equal(1, lines.BadLines);
        Assert.Equal(new FileInfo(path).Length - "{\"c\":".Length, lines.GoodLength);
    }

    [Fact]
    public void CommandForm_json_round_trips()
    {
        var form = new CommandForm("files.copy",
            [new("Targets", (IReadOnlyList<string>)[@"C:\src\a b.txt", "\"quoted\""]), new("Destination", @"C:\dést")],
            [new("Overwrite", true), new("Preview", true)]);

        CommandForm back = CommandForm.FromJson(form.ToJson());

        Assert.Equal(form.ToJson(), back.ToJson());
        Assert.Equal("files.copy", back.Id);
        Assert.Equal([@"C:\src\a b.txt", "\"quoted\""], Assert.IsType<IReadOnlyList<string>>(back.Get("Targets"), exactMatch: false));
        Assert.Equal(true, back.Get("Overwrite"));
        Assert.Throws<FormatException>(() => CommandForm.FromJson("{\"id\":\"x\",\"args\":{\"A\":1}}"));
    }

    [Theory]
    [InlineData(Invoker.User, "Erase", PolicyVerdict.Allow)]
    [InlineData(Invoker.User, "Fetch", PolicyVerdict.Allow)]
    [InlineData(Invoker.LiveView, "Change", PolicyVerdict.Deny)]
    [InlineData(Invoker.Ai, "Change", PolicyVerdict.Deny)]
    public async Task Preview_runs_are_not_confirmed(Invoker invoker, string line, PolicyVerdict expected)
    {
        using CommandHost host = EngineHost.Build();
        ISession session = await EngineHost.SessionAsync(host);
        BoundCommand command = await EngineHost.BindAsync(host, session, line);

        PolicyDecision decision = new SafetyPolicy().Decide(command, new InvocationInfo(invoker, Provenance.BuiltIn, 1, RunMode.Preview));

        Assert.Equal(expected, decision.Verdict);
    }

    /// <summary>Gives a few bytes, then fails like a disk that filled up.</summary>
    private sealed class FailingStream : Stream
    {
        private bool _gave;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_gave)
            {
                throw new IOException("There is not enough space on the disk.");
            }

            _gave = true;
            buffer[offset] = (byte)'x';
            return 1;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
