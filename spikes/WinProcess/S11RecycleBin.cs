using System.Diagnostics;
using System.Security.Cryptography;

namespace XTerminal.Spikes.WinProcess;

/// <summary>S-11: programmatic restore from the Recycle Bin and the CanRecycle prediction (§3.6).</summary>
internal static class S11RecycleBin
{
    private enum Restore
    {
        None,
        Move,
        ShellVerb,
    }

    private static readonly string[] Headers =
        ["Case", "Path length", "Size", "Predicted", "Reason", "Shell delete", "Outcome", "Prediction matches", "Restore", "Restore time"];

    public static async Task RunAsync(Workspace ws, Report r)
    {
        Log.Write("S-11: Recycle Bin");
        r.Heading(2, "S-11 Recycle Bin undo");
        VolumeTable(r);

        r.Para("Every case uses files the harness creates. Shell delete = `SHFileOperationW(FO_DELETE, " +
            "FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT)`, which may delete permanently " +
            "without saying so; the outcome is read afterwards from the volume's `$Recycle.Bin`. Restore by " +
            "move = move `$R…` back and delete `$I…`; by shell verb = `Shell.Application` → Recycle Bin → " +
            "\"undelete\". Items not restored are purged from the bin at the end.");
        string local = ws.Dir("s11");
        var rows = new List<IReadOnlyList<string>>
        {
            await Cases.RowAsync("file, restore by move", 10, () => FileCaseAsync("Local file, restore by move", Path.Combine(local, "restore move ü.txt"), Restore.Move)).ConfigureAwait(false),
            await Cases.RowAsync("file, restore by shell verb", 10, () => FileCaseAsync("Local file, restore by shell verb", Path.Combine(local, "restore verb.txt"), Restore.ShellVerb)).ConfigureAwait(false),
            await Cases.RowAsync("folder, restore by move", 10, () => FolderCaseAsync("Local folder (2 files), restore by move", Path.Combine(local, "folder case"))).ConfigureAwait(false),
            await Cases.RowAsync("long path", 10, () => FileCaseAsync("Path longer than MAX_PATH", LongPath(local), Restore.Move)).ConfigureAwait(false),
            await Cases.RowAsync("oversized", 10, () => OversizedAsync(Path.Combine(local, "oversized.bin"))).ConfigureAwait(false),
        };

        var extra = new List<string>(ws.Options.Paths);
        if (ws.Options.AllVolumes)
        {
            string? tempRoot = RecycleBin.VolumeRoot(local);
            extra.AddRange(DriveInfo.GetDrives()
                .Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable && !string.Equals(d.RootDirectory.FullName, tempRoot, StringComparison.OrdinalIgnoreCase))
                .Select(d => d.RootDirectory.FullName));
        }

        foreach (string dir in extra)
        {
            string folder = Path.Combine(dir, "xTerminal-S11-" + Guid.NewGuid().ToString("N")[..6]);
            rows.Add(await Cases.RowAsync(dir, 10, async () =>
            {
                Directory.CreateDirectory(folder);
                try
                {
                    return await FileCaseAsync($"`{dir}`", Path.Combine(folder, "item.txt"), Restore.Move).ConfigureAwait(false);
                }
                finally
                {
                    TryDelete(folder);
                }
            }).ConfigureAwait(false));
        }

        if (ws.Options.Paths.Count == 0)
        {
            rows.Add(["UNC share", "not tested: pass `--path \\\\server\\share\\folder`", "", "", "", "", "", "", "", ""]);
            rows.Add(["USB drive", "not tested: pass `--path E:\\folder` (or `--all-volumes`)", "", "", "", "", "", "", "", ""]);
        }

        r.Table(Headers, rows);
    }

    private static void VolumeTable(Report r)
    {
        var rows = new List<IReadOnlyList<string>>();
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady)
            {
                rows.Add([drive.Name, "not ready", "", ""]);
                continue;
            }

            Prediction p = RecycleBin.Predict(Path.Combine(drive.RootDirectory.FullName, "item.txt"), 1024);
            rows.Add([drive.Name, Cases.YesNo(p.CanRecycle), p.Reason, p.Facts]);
        }

        r.Para("Prediction for a 1 KB file at each volume's root (nothing is written):");
        r.Table(["Volume", "Predicted CanRecycle", "Reason", "Facts"], rows);
    }

    private static string LongPath(string root)
    {
        string dir = root;
        while (dir.Length < 250)
        {
            dir = Path.Combine(dir, "long-folder-name-0123456789");
        }

        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "long-path-item.txt");
    }

    private static async Task<IReadOnlyList<string>> FileCaseAsync(string name, string path, Restore restore)
    {
        await File.WriteAllTextAsync(path, "S-11 test content " + Guid.NewGuid()).ConfigureAwait(false);
        return await CaseAsync(name, path, new FileInfo(path).Length, restore).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<string>> FolderCaseAsync(string name, string path)
    {
        Directory.CreateDirectory(path);
        await File.WriteAllTextAsync(Path.Combine(path, "a.txt"), "a").ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(path, "b.txt"), "b").ConfigureAwait(false);
        return await CaseAsync(name, path, 2, Restore.Move).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<string>> OversizedAsync(string path)
    {
        (_, long? capacityMb) = RecycleBin.VolumeSettings(RecycleBin.VolumeRoot(Path.GetDirectoryName(path)!) ?? "");
        if (capacityMb is not long mb)
        {
            return ["Bigger than the bin (sparse file)", "", "", "", "", "", "not tested: the volume has no MaxCapacity value", "", "", ""];
        }

        long size = (mb + 16) * 1024 * 1024;
        await using (var stream = new FileStream(path, FileMode.Create, FileAccess.ReadWrite))
        {
            if (!RecycleBin.MakeSparse(stream))
            {
                return ["Bigger than the bin (sparse file)", "", "", "", "", "", "not tested: couldn't make a sparse file (" + Native.LastError() + ")", "", "", ""];
            }

            stream.SetLength(size);
        }

        try
        {
            return await CaseAsync($"Bigger than the bin ({mb + 16} MB sparse file)", path, size, Restore.None).ConfigureAwait(false);
        }
        finally
        {
            TryDelete(path);
        }
    }

    private static async Task<IReadOnlyList<string>> CaseAsync(string name, string path, long size, Restore restore)
    {
        string before = Hash(path);
        Prediction prediction = RecycleBin.Predict(path, size);
        (int code, bool aborted) = RecycleBin.Recycle(path);
        string shell = $"0x{code:X}" + (aborted ? ", aborted" : "");
        await Task.Delay(200).ConfigureAwait(false);
        bool exists = File.Exists(path) || Directory.Exists(path);
        List<BinEntry> entries = exists ? [] : RecycleBin.Find(path);
        string outcome = exists ? "not deleted" : entries.Count > 0 ? "recycled" : "deleted permanently";
        if (!exists && entries.Count == 0 && RecycleBin.BinFolder(path) is null)
        {
            outcome = "gone; no readable bin on this volume (treated as permanent)";
        }

        bool recycled = entries.Count > 0;
        string matches = exists ? "n/a (not deleted)" : Cases.YesNo(prediction.CanRecycle == recycled);
        string restored = "n/a";
        string restoreTime = "";
        if (recycled)
        {
            BinEntry entry = entries[^1];
            var clock = Stopwatch.StartNew();
            switch (restore)
            {
                case Restore.Move:
                    RecycleBin.RestoreByMove(entry);
                    restored = "by move: ";
                    break;
                case Restore.ShellVerb:
                    restored = RecycleBin.RestoreByShellVerb(entry) + ": ";
                    for (int i = 0; i < 60 && !File.Exists(path) && !Directory.Exists(path); i++)
                    {
                        await Task.Delay(50).ConfigureAwait(false);
                    }

                    break;
                default:
                    RecycleBin.Purge(entry);
                    restored = "not restored (purged)";
                    break;
            }

            restoreTime = Cases.Ms(clock.Elapsed.TotalMilliseconds);
            if (restore != Restore.None)
            {
                bool back = File.Exists(path) || Directory.Exists(path);
                restored += back ? Hash(path) == before ? "content identical" : "back, content differs" : "not back";
                foreach (BinEntry leftover in RecycleBin.Find(path).Where(e => File.Exists(e.InfoPath)))
                {
                    RecycleBin.Purge(leftover);
                }
            }
        }

        TryDelete(path);
        return [name, path.Length.ToString(System.Globalization.CultureInfo.InvariantCulture), size.ToString("N0", System.Globalization.CultureInfo.InvariantCulture),
            Cases.YesNo(prediction.CanRecycle), prediction.Reason, shell, outcome, matches, restored, restoreTime];
    }

    private static string Hash(string path)
    {
        if (Directory.Exists(path))
        {
            return string.Join(",", Directory.EnumerateFiles(path).Order(StringComparer.Ordinal).Select(Hash));
        }

        if (!File.Exists(path) || new FileInfo(path).Length > 1024 * 1024)
        {
            return File.Exists(path) ? "large" : "missing";
        }

        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
            else if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
