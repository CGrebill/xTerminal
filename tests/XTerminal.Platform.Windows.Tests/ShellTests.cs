using System.ComponentModel;
using System.Globalization;
using XTerminal.Core.Engine;
using XTerminal.Extensibility;

namespace XTerminal.Platform.Windows.Tests;

/// <summary>The S3 Windows adapters (build plan 6.4, 6.7): the shell's default apps, the known folders and the ANSI code
/// page. The tests that call Windows skip elsewhere. No test opens a real app.</summary>
public sealed class ShellTests
{
    private const string _windowsOnly = "The shell, the known folders and the code pages are Windows features.";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Known_folders_are_absolute_and_exist()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        var folders = new WindowsKnownFolders();

        string? desktop = folders.Find(KnownFolder.Desktop);
        string? downloads = folders.Find(KnownFolder.Downloads);

        Assert.NotNull(desktop);
        Assert.NotNull(downloads);
        Assert.True(Path.IsPathFullyQualified(desktop), desktop);
        Assert.True(Path.IsPathFullyQualified(downloads), downloads);
        Assert.True(Directory.Exists(desktop), desktop);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), desktop, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task No_association_is_explained()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        string folder = Path.Combine(Path.GetTempPath(), "xt-shell-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(folder);
        try
        {
            string extension = ".xt" + Guid.NewGuid().ToString("N")[..8];
            string file = Path.Combine(folder, "unknown" + extension);
            await File.WriteAllTextAsync(file, "nothing opens this", Token);

            // A runner may offer "Open with" instead of failing; then the call returns, or waits on the dialog. Either way
            // this runner can't show the error, so the test skips rather than hang CI.
            Task<Exception?> open = Task.Run(async () =>
            {
                try
                {
                    await new WindowsShellOpen().OpenAsync(file, Token);
                    return null;
                }
                catch (Exception e)
                {
                    return e;
                }
            }, Token);
            Task done = await Task.WhenAny(open, Task.Delay(TimeSpan.FromSeconds(15), Token));
            Assert.SkipUnless(done == open, "The shell didn't answer within 15 s: it is probably showing \"Open with\".");
            Exception? failure = await open;
            Assert.SkipWhen(failure is null, "The shell offered \"Open with\" instead of reporting that no app is set.");

            CommandException error = Assert.IsType<CommandException>(failure);
            Assert.Equal("files.no-app", error.Code);
            Assert.Equal($"No app is set to open {extension} files.", error.Message);
            Assert.Contains("View", error.Hint, StringComparison.Ordinal);
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (IOException)
            {
                // An "Open with" dialog may still hold the file; the skip above must stay a skip.
            }
        }
    }

    [Fact]
    public async Task Missing_file_is_not_found()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        // In a folder that exists, so only the file is missing.
        string missing = Path.Combine(Path.GetTempPath(), "xt-missing-" + Guid.NewGuid().ToString("N")[..12] + ".txt");

        CommandException error = await Assert.ThrowsAsync<CommandException>(async () => await new WindowsShellOpen().OpenAsync(missing, Token));

        Assert.Equal("files.not-found", error.Code);
    }

    [Fact]
    public void Ansi_code_page_is_read()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);
        int ansi = WindowsCodePages.Ansi;

        // On an en-US runner it is the culture's; on any runner it is a code page .NET knows.
        if (CultureInfo.CurrentCulture.Name == "en-US")
        {
            Assert.Equal(CultureInfo.CurrentCulture.TextInfo.ANSICodePage, ansi);
        }

        Assert.InRange(ansi, 1, 65535);
        Assert.NotNull(System.Text.CodePagesEncodingProvider.Instance.GetEncoding(ansi) ?? System.Text.Encoding.GetEncoding(ansi));
    }

    [Theory]
    [InlineData(1155, "files.no-app")]
    [InlineData(1223, "files.open-cancelled")]
    [InlineData(2, "files.not-found")]
    [InlineData(3, "files.not-found")]
    [InlineData(5, "files.access-denied")]
    public void Shell_errors_are_explained(int error, string code)
    {
        // The mapping only, with the default (Windows) explainer: it calls nothing in Windows for these, so it runs
        // everywhere.
        var shell = new WindowsShellOpen();

        CommandException explained = shell.Explain(new Win32Exception(error), @"C:\src\app\data.xyz");

        Assert.Equal(code, explained.Code);
    }
}
