using XTerminal.Core.Language;
using XTerminal.Core.Engine;
using static XTerminal.Platform.Windows.Tests.ProcessTestSupport;

namespace XTerminal.Platform.Windows.Tests;

/// <summary>Decoding real programs' output (build plan 7.7; D-083 item 2): UTF-8 when the line is valid UTF-8, else the
/// console's OEM code page. Windows only.</summary>
public sealed class CodePageTests
{
    private static readonly string[] Names = ["café", "naïve", "Zürich", "señor", "Ελλάδα", "Москва", "日本語"];

    private static void Record(string text) => TestContext.Current.TestOutputHelper?.WriteLine(text);

    [Fact]
    public async Task Oem_and_utf8_decode()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string folder = Directory.CreateTempSubdirectory("xt-cp-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "résumé.txt"), "x");
            using CommandHost host = Host(folder, null);
            ISession session = host.CreateSession("cp", folder);

            // cmd's dir writes the OEM code page; é exists in every OEM code page a runner uses (437, 850).
            IBlock dir = await ProcessLauncherTests.RunToEndAsync(host, session, "Run cmd /c dir /b");
            Assert.Equal(BlockState.Succeeded, dir.State);
            Assert.Contains("résumé.txt", BlockText(dir), StringComparison.Ordinal);

            // A program that writes UTF-8 bytes decodes as UTF-8.
            IBlock utf8 = await ProcessLauncherTests.RunToEndAsync(host, session, RunChild("utf8"));
            Assert.Equal(BlockState.Succeeded, utf8.State);
            Assert.All(Names, name => Assert.Contains(name, BlockText(utf8), StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Code_page_65001()
    {
        // Q6: does `chcp 65001` make a .NET child's Console.Out write UTF-8 under CreateNoWindow? Recorded either way; it
        // informs owner question 3. Fails only on a crash.
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsOnly);
        string folder = Directory.CreateTempSubdirectory("xt-65001-").FullName;
        try
        {
            using CommandHost host = Host(folder, null);
            ISession session = host.CreateSession("cp", folder);
            IBlock plain = await ProcessLauncherTests.RunToEndAsync(host, session, RunChild("names"));
            IBlock chcp = await ProcessLauncherTests.RunToEndAsync(host, session, $"Run cmd /c \"chcp 65001 >nul & \"{ChildPath}\" names\"");
            Record($"Without chcp: {Count(plain)} of {Names.Length} names decoded right ({plain.State}).");
            Record($"With chcp 65001: {Count(chcp)} of {Names.Length} names decoded right ({chcp.State}).");
            Assert.True(plain.State.IsFinal() && chcp.State.IsFinal());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static int Count(IBlock block) => Names.Count(name => BlockText(block).Contains(name, StringComparison.Ordinal));
}
