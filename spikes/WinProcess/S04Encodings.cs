using System.Text;

namespace XTerminal.Spikes.WinProcess;

/// <summary>S-04: which bytes programs write for non-ASCII names under CreateNoWindow (§7.3 Encoding).</summary>
internal static class S04Encodings
{
    private static readonly string[] Names = ["café.txt", "naïve résumé.txt", "Ελληνικά.txt", "日本語.txt", "emoji 😀.txt", "ü ß €.txt", "plain.txt"];

    public static async Task RunAsync(Workspace ws, Report r)
    {
        Log.Write("S-04: encodings");
        r.Heading(2, "S-04 Encodings");
        string dir = ws.Dir("enc");
        foreach (string name in Names)
        {
            File.WriteAllText(Path.Combine(dir, name), "x");
        }

        int oem = (int)Native.GetOEMCP();
        int ansi = (int)Native.GetACP();
        var decoders = new (string Label, Encoding Encoding)[]
        {
            ("utf-8", new UTF8Encoding(false)),
            ($"oem {oem}", Encoding.GetEncoding(oem)),
            ($"ansi {ansi}", Encoding.GetEncoding(ansi)),
            ("utf-16le", Encoding.Unicode),
        };
        r.Para($"Folder with {Names.Length} names: {string.Join(", ", Names.Select(n => "`" + n + "`"))}. " +
            $"GetOEMCP = {oem}, GetACP = {ansi}. Each output is decoded with each candidate; the cell counts the " +
            "names that come out exactly, one per line.");

        var cases = new List<(string Name, LaunchSpec Spec)>
        {
            ("cmd /c dir /b", new LaunchSpec { Program = LaunchSpec.CmdExe, RawArguments = $"/d /c dir /b \"{dir}\"" }),
            ("cmd /u /c dir /b", new LaunchSpec { Program = LaunchSpec.CmdExe, RawArguments = $"/d /u /c dir /b \"{dir}\"" }),
            ("cmd /c chcp 65001 & dir /b", new LaunchSpec { Program = LaunchSpec.CmdExe, RawArguments = $"/d /s /c \"chcp 65001 >nul & dir /b \"{dir}\"\"" }),
            (".NET console app (Child list, default Console encoding)", ws.ChildSpec("list", dir)),
        };
        string pythonCode = "import os, sys\nfor n in sorted(os.listdir(sys.argv[1])): print(n)";
        if (ws.Tools["python"] is string python)
        {
            cases.Add(("python, default", LaunchSpec.For(python, "-c", pythonCode, dir) with { Environment = new Dictionary<string, string?> { ["PYTHONUTF8"] = null, ["PYTHONIOENCODING"] = null } }));
            cases.Add(("python, PYTHONUTF8=1", LaunchSpec.For(python, "-c", pythonCode, dir) with { Environment = new Dictionary<string, string?> { ["PYTHONUTF8"] = "1", ["PYTHONIOENCODING"] = null } }));
            cases.Add(("python, PYTHONIOENCODING=utf-8", LaunchSpec.For(python, "-c", pythonCode, dir) with { Environment = new Dictionary<string, string?> { ["PYTHONUTF8"] = null, ["PYTHONIOENCODING"] = "utf-8" } }));
        }

        foreach (string shell in (string[])["powershell", "pwsh"])
        {
            if (ws.Tools[shell] is string ps)
            {
                cases.Add(($"{shell} Get-ChildItem -Name", LaunchSpec.For(ps, "-NoProfile", "-NonInteractive", "-Command", $"Get-ChildItem -Name -LiteralPath '{dir}'")));
            }
        }

        if (ws.Tools["git"] is string git)
        {
            string repo = await ws.GitRepoAsync("enc-repo").ConfigureAwait(false);
            foreach (string name in Names)
            {
                File.WriteAllText(Path.Combine(repo, name), "x");
            }

            await using (await CapturedRun.RunAsync(LaunchSpec.For(git, "add", ".") with { WorkingFolder = repo, Environment = ws.GitEnv() }, 30000).ConfigureAwait(false))
            {
            }

            cases.Add(("git ls-files (core.quotepath=false)", LaunchSpec.For(git, "-c", "core.quotepath=false", "ls-files") with { WorkingFolder = repo, Environment = ws.GitEnv() }));
        }

        var rows = new List<IReadOnlyList<string>>();
        foreach ((string name, LaunchSpec spec) in cases)
        {
            rows.Add(await Cases.RowAsync(name, 5, async () =>
            {
                await using CapturedRun run = await CapturedRun.RunAsync(spec, 30000).ConfigureAwait(false);
                byte[] bytes = run.StdoutBytes;
                string counts = string.Join(", ", decoders.Select(d => $"{d.Label} {Count(d.Encoding.GetString(bytes))}/{Names.Length}"));
                return [name, run.StartError ?? run.ExitText, counts, CafeBytes(bytes), Report.Excerpt(run.Stderr, 1, 160)];
            }).ConfigureAwait(false));
        }

        r.Table(["Program", "Exit", "Names correct by decoder", "Bytes of the `café.txt` line", "stderr"], rows);

        IReadOnlyList<string> oemRow = await Cases.RowAsync("Child oem", 3, async () =>
        {
            await using CapturedRun run = await CapturedRun.RunAsync(ws.ChildSpec("oem"), 10000).ConfigureAwait(false);
            var lines = new List<string>();
            foreach (byte[] line in SplitLines(run.StdoutBytes))
            {
                string label = Encoding.ASCII.GetString(line.TakeWhile(b => b != (byte)':').ToArray());
                Encoding? encoding = label.StartsWith("oem", StringComparison.Ordinal) ? Encoding.GetEncoding(oem)
                    : label.StartsWith("ansi", StringComparison.Ordinal) ? Encoding.GetEncoding(ansi) : label == "utf8" ? Encoding.UTF8 : null;
                if (encoding is not null)
                {
                    lines.Add($"{encoding.GetString(line).Trim()} ({line.Length} bytes)");
                }
            }

            return ["Child oem (sample `café ü ß € Ωμέγα 日本 😀` in OEM, ANSI and UTF-8)", string.Join("<br>", lines), Report.Excerpt(run.Stderr, 1, 160)];
        }).ConfigureAwait(false);
        r.Table(["Case", "Each line decoded with its own code page", "Code pages reported"], [oemRow]);

        string[] args = ["café", "日本語 ü", "emoji 😀", "Ελληνικά"];
        IReadOnlyList<string> argRow = await Cases.RowAsync("echo-args", 2, async () =>
        {
            await using CapturedRun run = await CapturedRun.RunAsync(ws.ChildSpec(["echo-args", .. args]), 10000).ConfigureAwait(false);
            string expected = System.Text.Json.JsonSerializer.Serialize(args, HarnessJson.Default.StringArray);
            return ["Non-ASCII arguments through ArgumentList (CreateProcessW) to a .NET child", run.Stdout.Trim() == expected ? "round-trips" : "differs: " + run.Stdout.Trim()];
        }).ConfigureAwait(false);
        r.Table(["Case", "Result"], [argRow]);
    }

    private static int Count(string text)
    {
        HashSet<string> lines = text.Replace("\r", "", StringComparison.Ordinal).Split('\n').Select(l => l.Trim('﻿', ' ')).ToHashSet(StringComparer.Ordinal);
        return Names.Count(lines.Contains);
    }

    private static IEnumerable<byte[]> SplitLines(byte[] bytes)
    {
        int start = 0;
        for (int i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] == (byte)'\n')
            {
                yield return bytes[start..i].Where(b => b != (byte)'\r').ToArray();
                start = i + 1;
            }
        }

        if (start < bytes.Length)
        {
            yield return bytes[start..];
        }
    }

    /// <summary>The hex bytes of the line that starts with "caf" (ASCII or UTF-16LE).</summary>
    private static string CafeBytes(byte[] bytes)
    {
        for (int i = 0; i + 2 < bytes.Length; i++)
        {
            bool ascii = bytes[i] == (byte)'c' && bytes[i + 1] == (byte)'a' && bytes[i + 2] == (byte)'f';
            bool utf16 = i + 5 < bytes.Length && bytes[i] == (byte)'c' && bytes[i + 1] == 0 && bytes[i + 2] == (byte)'a' && bytes[i + 3] == 0 && bytes[i + 4] == (byte)'f';
            if (ascii || utf16)
            {
                int end = i;
                while (end < bytes.Length && end - i < 24 && bytes[end] != (byte)'\r' && bytes[end] != (byte)'\n')
                {
                    end++;
                }

                return "`" + Convert.ToHexString(bytes, i, end - i) + "`";
            }
        }

        return "not found";
    }
}
