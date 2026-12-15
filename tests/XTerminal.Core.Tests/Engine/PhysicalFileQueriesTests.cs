using System.Diagnostics;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Engine;

/// <summary>The <c>System.IO</c> adapter (D-089 item 4). Windows only: paths are Windows paths.</summary>
public sealed class PhysicalFileQueriesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "xterminal-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task PhysicalFileQueries_lists_a_folder()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths.");
        Directory.CreateDirectory(Path.Combine(_root, "sub"));
        await File.WriteAllTextAsync(Path.Combine(_root, "a.txt"), "hello", TestContext.Current.CancellationToken);
        var files = new PhysicalFileQueries();

        List<FileEntry> entries = await ListAsync(files, _root, includeHidden: false);

        Assert.Equal(["a.txt", "sub"], entries.Select(e => e.Name).Order(StringComparer.OrdinalIgnoreCase));
        FileEntry file = entries.Single(e => e.Name == "a.txt");
        Assert.False(file.IsFolder);
        Assert.Equal(5, file.Length);
        Assert.Equal(".txt", file.Extension);
        Assert.True(entries.Single(e => e.Name == "sub").IsFolder);
        Assert.Equal(Path.Combine(_root, "sub"), (await files.GetAsync(Path.Combine(_root, "sub"), TestContext.Current.CancellationToken))!.FullPath);
        Assert.Null(await files.GetAsync(Path.Combine(_root, "missing"), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => ListAsync(files, Path.Combine(_root, "missing"), false));
    }

    [Fact]
    public async Task PhysicalFileQueries_reads_the_hidden_attribute()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths.");
        Directory.CreateDirectory(_root);

        // The attribute hides a file, not its name: secret.txt is hidden, .dotfile is not.
        string hidden = Path.Combine(_root, "secret.txt");
        await File.WriteAllTextAsync(hidden, "x", TestContext.Current.CancellationToken);
        File.SetAttributes(hidden, FileAttributes.Hidden);
        await File.WriteAllTextAsync(Path.Combine(_root, ".dotfile"), "x", TestContext.Current.CancellationToken);
        var files = new PhysicalFileQueries();

        Assert.Equal([".dotfile"], (await ListAsync(files, _root, includeHidden: false)).Select(e => e.Name));
        List<FileEntry> all = await ListAsync(files, _root, includeHidden: true);
        Assert.Equal([".dotfile", "secret.txt"], all.Select(e => e.Name).Order(StringComparer.Ordinal));
        Assert.True(all.Single(e => e.Name == "secret.txt").Attributes.HasFlag(FileEntryAttributes.Hidden));
        Assert.False(all.Single(e => e.Name == ".dotfile").Attributes.HasFlag(FileEntryAttributes.Hidden));
    }

    [Fact]
    public void PhysicalFileQueries_parent_of_a_root_is_null()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows paths.");
        var files = new PhysicalFileQueries();

        Assert.Null(files.ParentOf(@"C:\"));
        Assert.Equal(@"C:\", files.ParentOf(@"C:\src"));
        Assert.Equal(@"C:\src", files.ParentOf(@"C:\src\app\"));
        Assert.Null(files.ParentOf(@"\\server\share"));
        Assert.Equal(@"\\server\share", files.ParentOf(@"\\server\share\x"));
    }

    [Fact]
    public async Task PhysicalFileQueries_does_not_traverse_into_a_junction()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Junctions are a Windows feature.");
        string target = Path.Combine(_root, "target");
        Directory.CreateDirectory(target);
        await File.WriteAllTextAsync(Path.Combine(target, "inside.txt"), "x", TestContext.Current.CancellationToken);
        string folder = Path.Combine(_root, "listed");
        Directory.CreateDirectory(folder);
        string junction = Path.Combine(folder, "link");
        using (Process mklink = Process.Start(new ProcessStartInfo("cmd.exe", $"/d /c mklink /J \"{junction}\" \"{target}\"")
        { CreateNoWindow = true, UseShellExecute = false })!)
        {
            await mklink.WaitForExitAsync(TestContext.Current.CancellationToken);
            Assert.SkipUnless(mklink.ExitCode == 0, "mklink /J failed.");
        }

        List<FileEntry> entries = await ListAsync(new PhysicalFileQueries(), folder, includeHidden: true);

        FileEntry link = Assert.Single(entries);
        Assert.True(link.IsFolder);
        Assert.True(link.Attributes.HasFlag(FileEntryAttributes.ReparsePoint));
    }

    [Fact]
    public async Task PhysicalFileQueries_flags_links_and_not_plain_folders()
    {
        // Only a link (a symbolic link or a junction: it has a target) is a ReparsePoint entry, so the walk skips it.
        // Other reparse points, such as OneDrive's cloud folders, aren't links; they can't be made here.
        Directory.CreateDirectory(Path.Combine(_root, "target"));
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(_root, "link"), Path.Combine(_root, "target"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Symbolic links need Developer Mode or elevation on Windows: " + e.Message);
        }

        List<FileEntry> entries = await ListAsync(new PhysicalFileQueries(), _root, includeHidden: true);

        Assert.True(entries.Single(e => e.Name == "link").Attributes.HasFlag(FileEntryAttributes.ReparsePoint));
        Assert.False(entries.Single(e => e.Name == "target").Attributes.HasFlag(FileEntryAttributes.ReparsePoint));
    }

    private static async Task<List<FileEntry>> ListAsync(PhysicalFileQueries files, string folder, bool includeHidden)
    {
        var entries = new List<FileEntry>();
        await foreach (FileEntry entry in files.ListAsync(folder, new FileListOptions(includeHidden), TestContext.Current.CancellationToken))
        {
            entries.Add(entry);
        }

        return entries;
    }
}

/// <summary>The lexical path rules Core applies on every OS.</summary>
public sealed class WindowsPathTests
{
    [Theory]
    [InlineData(@"C:\src\app", "..", @"C:\src")]
    [InlineData(@"C:\src", "..", @"C:\")]
    [InlineData(@"C:\", "..", @"C:\")]
    [InlineData(@"C:\src\app", @"D:\x\", @"D:\x")]
    [InlineData(@"\\server\share\a", @"..\..", @"\\server\share")]
    [InlineData(@"C:\src\app", @"\", @"C:\")]
    [InlineData(@"C:\src\app", @"\Windows", @"C:\Windows")]
    [InlineData(@"D:\work", "/tmp/x", @"D:\tmp\x")]
    public void Full_keeps_a_drive_root(string folder, string path, string expected) =>
        Assert.Equal(expected, Core.Language.WindowsPath.Full(folder, path));

    [Theory]
    [InlineData(@"C:\src\app", @"C:\src")]
    [InlineData(@"C:\src", @"C:\")]
    [InlineData(@"C:\", null)]
    [InlineData(@"\\server\share", null)]
    [InlineData(@"\\server\share\x", @"\\server\share")]
    public void Parent_stops_at_a_root(string path, string? expected) =>
        Assert.Equal(expected, Core.Language.WindowsPath.Parent(path));
}
