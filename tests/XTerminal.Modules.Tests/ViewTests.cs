using System.Text;
using XTerminal.Core.Engine;
using XTerminal.Core.Language;
using XTerminal.Core.Tests.Fakes;
using XTerminal.Extensibility;
using XTerminal.Modules.Files;
using XTerminal.Modules.Tests.Fixtures;

namespace XTerminal.Modules.Tests;

/// <summary><c>View</c> and <c>Open</c> (build plan 6.5).</summary>
public sealed class ViewTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task View_writes_text_as_code()
    {
        IBlock block = await RunAsync(FixtureHost.Files(), @"View docs\guide.md");

        Assert.Equal(BlockState.Succeeded, block.State);
        CodeItem code = Assert.IsType<CodeItem>(Assert.Single(Items(block)));
        Assert.Equal(new CodeItem("# Guide\nStep one\nTODO: step two", "md", @"C:\src\app\docs\guide.md", 1), code);
        Assert.Equal("guide.md · UTF-8 · CRLF · 3 lines", block.Summary);
    }

    [Theory]
    [InlineData("cat docs\\guide.md")]
    [InlineData("type docs\\guide.md")]
    public async Task View_spellings_reach_it(string line)
    {
        IBlock block = await RunAsync(FixtureHost.Files(), line);

        Assert.Equal("guide.md · UTF-8 · CRLF · 3 lines", block.Summary);
    }

    [Fact]
    public async Task View_writes_segments_of_500_lines()
    {
        string text = string.Join("\n", Enumerable.Range(1, 1201).Select(i => "line " + i));
        var context = new DirectContext(new InMemoryFileSystem().AddText(@"C:\r\long.txt", text), @"C:\r");

        await new View { File = new FilePath(@"C:\r\long.txt") }.RunAsync(context.Context, Token);

        CodeItem[] segments = [.. context.Items.Cast<CodeItem>()];
        Assert.Equal([1, 501, 1001], segments.Select(s => s.FirstLine));
        Assert.Equal([500, 500, 201], segments.Select(s => s.Text.Split('\n').Length));
        Assert.Equal("line 501", segments[1].Text.Split('\n')[0]);
        Assert.Equal("txt", segments[0].Language);
        Assert.Equal("long.txt · UTF-8 · LF · 1201 lines", context.SummaryText);
    }

    [Fact]
    public async Task View_stops_at_the_cap()
    {
        var context = new DirectContext(new InMemoryFileSystem().AddText(@"C:\r\a.log", "one\ntwo\nthree\nfour\n"), @"C:\r");

        await new View { File = new FilePath(@"C:\r\a.log"), MaxTextBytes = 8 }.RunAsync(context.Context, Token);

        Assert.Equal("one\ntwo", Assert.IsType<CodeItem>(context.Items[0]).Text);
        Assert.Equal("Showing the first 8 bytes of 19 bytes. The Editor opens large files (later in M1).",
            Assert.IsType<MessageItem>(context.Items[1]).Text);
    }

    [Theory]
    [InlineData("UTF-16 LE", "UTF-16 LE")]
    [InlineData("UTF-8 BOM", "UTF-8 with BOM")]
    [InlineData("ANSI", "ANSI (1252)")]
    public async Task View_names_the_encoding(string kind, string name)
    {
        byte[] content = kind switch
        {
            "UTF-16 LE" => [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("café\r\n")],
            "UTF-8 BOM" => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes("café\r\n")],
            _ => [(byte)'c', (byte)'a', (byte)'f', 0xE9, (byte)'\r', (byte)'\n'],
        };
        var context = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\a.txt", content), @"C:\r");

        await new View { File = new FilePath(@"C:\r\a.txt") }.RunAsync(context.Context, Token);

        Assert.Equal("café", Assert.IsType<CodeItem>(Assert.Single(context.Items)).Text);
        Assert.Equal($"a.txt · {name} · CRLF · 1 line", context.SummaryText);
    }

    [Fact]
    public async Task View_writes_an_image()
    {
        IBlock block = await RunAsync(FixtureHost.Files(), @"View docs\logo.png");

        ImageResult image = Assert.IsType<ImageResult>(Assert.Single(Items(block)));
        Assert.Equal("image/png", image.MediaType);
        Assert.Equal((4, 4), (image.Width, image.Height));
        Assert.Equal(FixtureHost.Logo, image.Bytes.ToArray());
        Assert.Equal(@"C:\src\app\docs\logo.png", image.Path);
        Assert.Equal("logo.png · PNG · 4 × 4", block.Summary);
    }

    [Fact]
    public async Task View_of_an_image_over_the_caps_shows_its_properties_and_a_link()
    {
        byte[] huge = [.. FixtureHost.Logo];
        huge[16] = 0;
        huge[17] = 0;
        huge[18] = 0x4E;
        huge[19] = 0x20; // 20,000 pixels wide
        var context = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\huge.png", huge), @"C:\r");

        await new View { File = new FilePath(@"C:\r\huge.png") }.RunAsync(context.Context, Token);

        PropertiesItem properties = Assert.IsType<PropertiesItem>(context.Items[0]);
        Assert.Equal("huge.png", properties.Title);
        Assert.Contains(new KeyValuePair<string, string>("Pixels", "20000 × 4"), properties.Properties);
        Assert.Equal(new LinkItem(@"C:\r\huge.png", "Open huge.png in its default app"), context.Items[1]);
        Assert.Equal("Too large to show here", context.SummaryText);
    }

    [Fact]
    public void Image_caps_match_cores_image_limits() =>
        Assert.Equal(
            (XTerminal.Core.Content.ImageLimits.MaxBytes, XTerminal.Core.Content.ImageLimits.MaxPixels, XTerminal.Core.Content.ImageLimits.MaxSide),
            (ImageCaps.MaxBytes, ImageCaps.MaxPixels, ImageCaps.MaxSide));

    [Fact]
    public async Task View_of_an_image_over_the_pixel_cap_shows_its_properties()
    {
        byte[] wide = [.. FixtureHost.Logo];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(wide.AsSpan(16), 10_000);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(wide.AsSpan(20), 5_000); // 50 megapixels, each side under 16,384
        var context = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\wide.png", wide), @"C:\r");

        await new View { File = new FilePath(@"C:\r\wide.png") }.RunAsync(context.Context, Token);

        Assert.IsType<PropertiesItem>(context.Items[0]);
        Assert.Equal("Too large to show here", context.SummaryText);
    }

    [Fact]
    public async Task View_follows_a_jpeg_past_long_metadata()
    {
        // 75 KB of metadata (an XMP-sized APP1 and an ICC-sized APP2) before the frame header: past the 64 KB sample.
        byte[] jpeg = LongJpeg();
        var context = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\photo.jpg", jpeg), @"C:\r");

        await new View { File = new FilePath(@"C:\r\photo.jpg") }.RunAsync(context.Context, Token);

        ImageResult image = Assert.IsType<ImageResult>(Assert.Single(context.Items));
        Assert.Equal(("image/jpeg", 4, 4), (image.MediaType, image.Width, image.Height));
        Assert.Equal(jpeg, image.Bytes);
    }

    /// <summary>SOI, an APP1 of 65,000 bytes, an APP2 of 10,000, then a 4 × 4 SOF0 and EOI.</summary>
    internal static byte[] LongJpeg() =>
    [
        0xFF, 0xD8,
        0xFF, 0xE1, 0xFD, 0xE8, .. new byte[65_000 - 2],
        0xFF, 0xE2, 0x27, 0x10, .. new byte[10_000 - 2],
        0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x04, 0x00, 0x04, 0x03, 0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
        0xFF, 0xD9,
    ];

    [Theory]
    [InlineData("access", null, @"xTerminal can't read C:\r\a.txt: access is denied.", "files.access-denied")]
    [InlineData("in use", null, @"xTerminal can't read C:\r\a.txt: another program is using it.", "files.in-use")]
    [InlineData("gone", null, @"There is no file C:\r\a.txt.", "files.not-found")]
    [InlineData("network", 70_000, @"xTerminal couldn't read C:\r\a.txt: The network path was not found.", null)]
    public async Task View_explains_a_file_it_cannot_read(string failure, int? after, string message, string? code)
    {
        var files = new FailingReads(new InMemoryFileSystem().AddText(@"C:\r\a.txt", string.Concat(Enumerable.Repeat("line\n", 20_000))))
            .Fail(@"C:\r\a.txt", CompareTests.ReadFailure(failure), after);
        var context = new DirectContext(files, @"C:\r");

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new View { File = new FilePath(@"C:\r\a.txt") }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal((message, code), (error.Message, error.Code));
    }

    [Fact]
    public async Task View_of_a_binary_file_shows_its_properties_and_a_link()
    {
        var context = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\app.dll", [0x4D, 0x5A, 0x90, 0, 3, 0]), @"C:\r");

        await new View { File = new FilePath(@"C:\r\app.dll") }.RunAsync(context.Context, Token);

        PropertiesItem properties = Assert.IsType<PropertiesItem>(context.Items[0]);
        Assert.Equal(["Size", "Content", "Modified"], properties.Properties.Select(p => p.Key));
        Assert.Equal("binary: NUL bytes", properties.Properties[1].Value);
        Assert.IsType<LinkItem>(context.Items[1]);
        Assert.Equal("Binary file, 6 bytes", context.SummaryText);
    }

    [Fact]
    public async Task View_of_a_program_offers_no_link_that_Open_would_refuse()
    {
        var context = new DirectContext(new InMemoryFileSystem().AddBytes(@"C:\r\setup.exe", [0x4D, 0x5A, 0x90, 0, 3, 0]), @"C:\r");

        await new View { File = new FilePath(@"C:\r\setup.exe") }.RunAsync(context.Context, Token);

        Assert.IsType<PropertiesItem>(Assert.Single(context.Items));
    }

    [Fact]
    public async Task View_downloads_a_cloud_file_it_was_asked_for()
    {
        InMemoryFileSystem files = FixtureHost.Files().AddCloudPlaceholder(FixtureHost.Here + @"\docs\remote.md", 5, "hello"u8.ToArray());

        IBlock block = await RunAsync(files, @"View docs\remote.md");

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal("Downloaded from the cloud to read it: 5 bytes", Assert.IsType<MessageItem>(Items(block)[0]).Text);
        Assert.Equal("hello", Assert.IsType<CodeItem>(Items(block)[1]).Text);
    }

    [Theory]
    [InlineData(@"C:\src\app\docs", "files.not-a-file", "To see what is in it: `List C:\\src\\app\\docs`")]
    [InlineData(@"C:\src\app\gone.md", "files.not-found", null)]
    public async Task View_refuses_folders_and_missing_files(string path, string code, string? hint)
    {
        var context = new DirectContext(FixtureHost.Files());

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new View { File = new FilePath(path) }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal(code, error.Code);
        Assert.Equal(hint, error.Hint);
    }

    [Theory]
    [InlineData("Open README.md", @"C:\src\app\README.md", "Opened README.md")]
    [InlineData("Open docs", @"C:\src\app\docs", "Opened docs")]
    [InlineData(@"Open docs\logo.png", @"C:\src\app\docs\logo.png", "Opened logo.png")]
    public async Task Open_hands_the_path_to_the_shell(string line, string path, string summary)
    {
        var shell = new FakeShellOpen();
        CommandHost host = FixtureHost.Build(shell: shell);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(host, session, line, Token);

        Assert.Equal(BlockState.Succeeded, block.State);
        Assert.Equal([path], shell.Opened);
        Assert.Equal(summary, block.Summary);
    }

    [Fact]
    public async Task Open_in_preview_starts_no_app()
    {
        // A Preview pass changes nothing (§3.5), so it gets a shell that opens nothing.
        var shell = new FakeShellOpen();
        using CommandHost host = FixtureHost.Build(shell: shell);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);
        Interpretation interpretation = await FixtureHost.InterpretAsync(host, session, "Open README.md", Token);
        BindResult bound = host.Language.Bind(interpretation.Top!, session.CreateParseContext());

        IBlock block = host.Runner.Start(bound.Command!, session, new InvocationInfo(Invoker.User, Provenance.BuiltIn, 0, RunMode.Preview));
        await FixtureHost.CompleteAsync(block, answer: null, Token);

        Assert.Equal(BlockState.Previewed, block.State);
        Assert.Empty(shell.Opened);
        Assert.Equal("Would open README.md", block.Summary);
    }

    [Theory]
    [InlineData("setup.exe", "To run it: `Run .\\setup.exe`")]
    [InlineData("setup.cmd", "To run it: `Run .\\setup.cmd`")]
    [InlineData("app.js", "To read it: `View .\\app.js`")]
    [InlineData("build.ps1", "To read it: `View .\\build.ps1`")]
    [InlineData("tweak.reg", "To read it: `View .\\tweak.reg`")]
    [InlineData("tool.msi", null)]
    [InlineData("App.lnk", null)]
    public async Task Open_refuses_files_that_run_code(string name, string? hint)
    {
        var shell = new FakeShellOpen();
        var context = new DirectContext(FixtureHost.Files().AddFile(FixtureHost.Here + @"\" + name), shell: shell);

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new Open { Target = new FileOrFolder(FixtureHost.Here + @"\" + name) }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal("files.runs-code", error.Code);
        Assert.Equal($"Open doesn't start programs or scripts: {name} would run.", error.Message);
        Assert.Equal(hint, error.Hint);
        Assert.Empty(shell.Opened);
    }

    [Theory]
    [InlineData(".exe .com .bat .cmd", "Run")]
    [InlineData(".ps1 .psm1 .vbs .vbe .js .jse .wsf .wsh .hta .reg", "View")]
    [InlineData(".msi .msix .msixbundle .appx .appxbundle .msc .cpl .scr .pif .lnk .url .application .appref-ms", null)]
    public async Task Open_refuses_every_listed_type(string extensions, string? hintWord)
    {
        foreach (string extension in extensions.Split(' '))
        {
            foreach (string name in new[] { "x" + extension, "X" + extension.ToUpperInvariant() })
            {
                var shell = new FakeShellOpen();
                var context = new DirectContext(FixtureHost.Files().AddFile(FixtureHost.Here + @"\" + name), shell: shell);

                CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
                    new Open { Target = new FileOrFolder(FixtureHost.Here + @"\" + name) }.RunAsync(context.Context, Token).AsTask());

                Assert.Equal("files.runs-code", error.Code);
                Assert.Equal(hintWord is null ? null : $"`{hintWord} .\\{name}`", error.Hint?[error.Hint.IndexOf('`', StringComparison.Ordinal)..]);
                Assert.Empty(shell.Opened);
            }
        }
    }

    [Fact]
    public async Task Open_names_a_program_elsewhere_by_its_full_path()
    {
        var context = new DirectContext(FixtureHost.Files().AddFile(FixtureHost.Here + @"\tools\setup.exe"));

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new Open { Target = new FileOrFolder(FixtureHost.Here + @"\tools\setup.exe") }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal(@"To run it: `Run C:\src\app\tools\setup.exe`", error.Hint);
    }

    [Fact]
    public async Task Open_without_a_shell_is_unavailable()
    {
        var context = new DirectContext(FixtureHost.Files(), shell: new NoShellOpen());

        CommandException error = await Assert.ThrowsAsync<CommandException>(() =>
            new Open { Target = new FileOrFolder(FixtureHost.Here + @"\README.md") }.RunAsync(context.Context, Token).AsTask());

        Assert.Equal("files.open-unavailable", error.Code);
    }

    [Fact]
    public async Task Open_takes_no_web_address()
    {
        CommandHost host = FixtureHost.Build();
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        Interpretation interpretation = await FixtureHost.InterpretAsync(host, session, "Open https://example.com", Token);

        Assert.NotEqual(EnterAction.Run, interpretation.Enter);
    }

    [Fact]
    public async Task Open_reports_a_shell_failure()
    {
        var shell = new FakeShellOpen { Failure = new CommandException("No app is set to open .md files", "files.no-app") };
        CommandHost host = FixtureHost.Build(shell: shell);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);

        IBlock block = await FixtureHost.RunAsync(host, session, "Open README.md", Token);

        Assert.Equal(BlockState.Failed, block.State);
        Assert.Contains(Items(block), i => i is ErrorItem { Code: "files.no-app" });
    }

    private static async Task<IBlock> RunAsync(InMemoryFileSystem files, string line)
    {
        CommandHost host = FixtureHost.Build(files);
        ISession session = await FixtureHost.SessionAsync(host, cancellationToken: Token);
        return await FixtureHost.RunAsync(host, session, line, Token);
    }

    private static IReadOnlyList<object> Items(IBlock block) => block.Items.Slice(0, int.MaxValue);
}
