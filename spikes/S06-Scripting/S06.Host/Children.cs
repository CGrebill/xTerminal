using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using XTerminal.Spikes.S06.Contracts;

namespace XTerminal.Spikes.S06.Host;

/// <summary>
/// The measurements. Each runs in a fresh child process started by <see cref="Report"/> and prints one JSON line,
/// so "cold" really means a new process.
/// </summary>
internal static class Children
{
    public static JsonObject Cold(long mainStarted, string set)
    {
        var refs = ScriptHost.References(set);
        var files = ScriptHost.ReadScript("Greet.cs", "cold");
        var roslynBefore = ScriptHost.RoslynLoaded();

        var first = Stopwatch.StartNew();
        var outcome = LazyCompiler.Compile(refs, "Greet_cold", files);
        first.Stop();

        var load = Stopwatch.StartNew();
        IReadOnlyList<string> output = [];
        if (outcome.Assembly is not null)
        {
            ScriptHost.Load(outcome.Assembly, "cold", out var loaded);
            output = ScriptHost.RunAll(loaded);
        }

        load.Stop();
        var mainToResult = Stopwatch.GetElapsedTime(mainStarted).TotalMilliseconds;

        var second = Stopwatch.StartNew();
        var again = LazyCompiler.Compile(refs, "Greet_second", ScriptHost.ReadScript("Greet.cs", "second"));
        second.Stop();

        return new JsonObject
        {
            ["set"] = set,
            ["refCount"] = refs.Count,
            ["refBytes"] = refs.Sum(p => new FileInfo(p).Length),
            ["success"] = outcome.Success && again.Success,
            ["diagnostics"] = new JsonArray([.. outcome.Diagnostics.Take(5).Select(d => JsonValue.Create(d))]),
            ["output"] = new JsonArray([.. output.Select(o => JsonValue.Create(o))]),
            ["roslynLoadedBeforeCompile"] = roslynBefore,
            ["firstCompileMs"] = first.Elapsed.TotalMilliseconds,
            ["firstCompileRoslynMs"] = outcome.Milliseconds,
            ["loadRunMs"] = load.Elapsed.TotalMilliseconds,
            ["mainToResultMs"] = mainToResult,
            ["secondCompileMs"] = second.Elapsed.TotalMilliseconds,
            ["processStartToMainMs"] = ProcessStartToMainMs(mainStarted),
        };
    }

    public static JsonObject Warm(string set, int count)
    {
        var refs = ScriptHost.References(set);
        var samples = new JsonArray();
        var success = true;
        for (var i = 0; i < count; i++)
        {
            var stopwatch = Stopwatch.StartNew();
            var outcome = LazyCompiler.Compile(refs, $"Greet_{i}", ScriptHost.ReadScript("Greet.cs", $"version {i}"));
            stopwatch.Stop();
            success &= outcome.Success;
            samples.Add(stopwatch.Elapsed.TotalMilliseconds);
        }

        return new JsonObject { ["set"] = set, ["success"] = success, ["samples"] = samples };
    }

    public static JsonObject Cache(long mainStarted, string folder)
    {
        Directory.CreateDirectory(folder);
        var files = ScriptHost.ReadScript("Greet.cs", "cached");
        var key = ScriptHost.CacheKey(files);
        var path = Path.Combine(folder, key + ".dll");
        var hit = File.Exists(path);
        byte[] bytes;
        if (hit)
        {
            bytes = File.ReadAllBytes(path);
        }
        else
        {
            var outcome = LazyCompiler.Compile(ScriptHost.ReferenceAssemblies(), "Greet_" + key, files);
            bytes = outcome.Assembly ?? throw new InvalidOperationException(string.Join(Environment.NewLine, outcome.Diagnostics));
            File.WriteAllBytes(path, bytes);
        }

        ScriptHost.Load(bytes, "cached", out var loaded);
        var output = ScriptHost.RunAll(loaded);
        var mainToResult = Stopwatch.GetElapsedTime(mainStarted).TotalMilliseconds;
        var names = ScriptHost.LoadedAssemblyNames();
        return new JsonObject
        {
            ["hit"] = hit,
            ["key"] = key,
            ["assemblyBytes"] = bytes.Length,
            ["output"] = new JsonArray([.. output.Select(o => JsonValue.Create(o))]),
            ["mainToResultMs"] = mainToResult,
            ["roslynLoaded"] = ScriptHost.RoslynLoaded(),
            ["compilerBoundaryLoaded"] = names.Contains("S06.Compiler"),
            ["loadedAssemblyCount"] = names.Count,
            ["nonFrameworkAssemblies"] = new JsonArray([.. names
                .Where(n => !n.StartsWith("System", StringComparison.Ordinal) && n != "netstandard" && n != "mscorlib")
                .Select(n => JsonValue.Create(n))]),
        };
    }

    public static JsonObject Unload(int reloads)
    {
        var refs = ScriptHost.ReferenceAssemblies();
        var result = new JsonObject();

        // 1. One version: load, run, unload, then collect until the weak reference dies.
        var greet = Compile(refs, "Greet_unload", "Greet.cs", "unload");
        var output = new List<string>();
        var stopwatch = Stopwatch.StartNew();
        var reference = ScriptHost.LoadRunUnload(greet, "unload", output);
        var collections = ScriptHost.WaitForUnload(reference);
        stopwatch.Stop();
        result["singleCollections"] = collections;
        result["singleMs"] = stopwatch.Elapsed.TotalMilliseconds;

        // 2. A script that leaves a callback with the host: the context must stay alive until the host drops it.
        var leaky = Compile(refs, "Leaky_unload", "Leaky.cs", null);
        var leakyReference = ScriptHost.LoadRunUnload(leaky, "leaky", output);
        result["leakyCollectionsWhileHeld"] = ScriptHost.WaitForUnload(leakyReference);
        ScriptContext.ClearCallbacks();
        result["leakyCollectionsAfterRelease"] = ScriptHost.WaitForUnload(leakyReference);

        // 3. Many versions, as with hot reload on save. Compile them first (these are warm compiles too).
        var versions = new List<byte[]>();
        var compileSamples = new JsonArray();
        for (var i = 0; i < reloads; i++)
        {
            var compile = Stopwatch.StartNew();
            versions.Add(Compile(refs, $"Greet_reload_{i}", "Greet.cs", $"reload {i}"));
            compile.Stop();
            compileSamples.Add(compile.Elapsed.TotalMilliseconds);
        }

        result["reloads"] = reloads;
        result["reloadCompileSamples"] = compileSamples;
        result["assemblyBytes"] = versions[0].Length;

        // 3a. Load, run and unload each version, then check every weak reference.
        var references = new List<WeakReference>();
        var reloadTime = Stopwatch.StartNew();
        for (var i = 0; i < versions.Count; i++)
        {
            references.Add(ScriptHost.LoadRunUnload(versions[i], $"reload_{i}", output));
        }

        reloadTime.Stop();
        foreach (var weak in references)
        {
            ScriptHost.WaitForUnload(weak, attempts: 3);
        }

        result["reloadLoadRunUnloadMeanMs"] = reloadTime.Elapsed.TotalMilliseconds / versions.Count;
        result["reloadStillAlive"] = references.Count(r => r.IsAlive);

        // 3b. Memory: a baseline, all versions kept loaded, then all unloaded again. Loaded code lives outside
        // the managed heap, so process private memory is the number that matters.
        var baseline = Memory();
        var kept = LoadAndKeep(versions);
        var whileKept = Memory();
        var keptReferences = UnloadAll(kept);
        foreach (var weak in keptReferences)
        {
            ScriptHost.WaitForUnload(weak, attempts: 3);
        }

        var afterUnload = Memory();
        result["keptStillAliveAfterUnload"] = keptReferences.Count(r => r.IsAlive);
        result["privateBytesBaseline"] = baseline.Private;
        result["privateBytesAllLoaded"] = whileKept.Private;
        result["privateBytesAfterUnload"] = afterUnload.Private;
        result["managedBytesBaseline"] = baseline.Managed;
        result["managedBytesAllLoaded"] = whileKept.Managed;
        result["managedBytesAfterUnload"] = afterUnload.Managed;
        return result;
    }

    public static JsonObject Errors()
    {
        var refs = ScriptHost.ReferenceAssemblies();
        LazyCompiler.Compile(refs, "WarmUp", ScriptHost.ReadScript("Greet.cs", "warm-up"));
        var broken = LazyCompiler.Compile(refs, "Broken", ScriptHost.ReadScript("Broken.cs"));
        var generator = LazyCompiler.Compile(refs, "UsesGenerator", ScriptHost.ReadScript("UsesGenerator.cs"));
        var throws = LazyCompiler.Compile(refs, "Throws", ScriptHost.ReadScript("Throws.cs"));
        string? frame = null;
        if (throws.Assembly is not null)
        {
            ScriptHost.Load(throws.Assembly, "throws", out var loaded);
            try
            {
                ScriptHost.RunAll(loaded);
            }
            catch (InvalidOperationException ex)
            {
                frame = ex.StackTrace?
                    .Split('\n')
                    .Select(l => l.Trim())
                    .FirstOrDefault(l => l.Contains("Throws.cs", StringComparison.Ordinal));
            }
        }

        return new JsonObject
        {
            ["brokenSuccess"] = broken.Success,
            ["brokenMs"] = broken.Milliseconds,
            ["brokenDiagnostics"] = new JsonArray([.. broken.Diagnostics.Select(d => JsonValue.Create(Relative(d)))]),
            ["generatorSuccess"] = generator.Success,
            ["generatorDiagnostics"] = new JsonArray([.. generator.Diagnostics.Take(3).Select(d => JsonValue.Create(Relative(d)))]),
            ["throwsFrame"] = frame is null ? null : Relative(frame),
        };
    }

    private static string Relative(string text) =>
        text.Replace(ScriptHost.ScriptsFolder + Path.DirectorySeparatorChar, string.Empty, StringComparison.Ordinal);

    private static byte[] Compile(IReadOnlyList<string> refs, string name, string file, string? marker)
    {
        var outcome = LazyCompiler.Compile(refs, name, ScriptHost.ReadScript(file, marker));
        return outcome.Assembly ?? throw new InvalidOperationException(string.Join(Environment.NewLine, outcome.Diagnostics));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<ScriptLoadContext> LoadAndKeep(List<byte[]> versions)
    {
        var kept = new List<ScriptLoadContext>();
        for (var i = 0; i < versions.Count; i++)
        {
            kept.Add(ScriptHost.Load(versions[i], $"kept_{i}", out var loaded));
            ScriptHost.RunAll(loaded);
        }

        return kept;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> UnloadAll(List<ScriptLoadContext> contexts)
    {
        var references = contexts.Select(c => new WeakReference(c)).ToList();
        foreach (var context in contexts)
        {
            context.Unload();
        }

        contexts.Clear();
        return references;
    }

    private static (long Managed, long Private) Memory()
    {
        // Aggressive: compact and give freed memory back to the OS, so the numbers are comparable.
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        using var process = Process.GetCurrentProcess();
        return (GC.GetTotalMemory(forceFullCollection: false), process.PrivateMemorySize64);
    }

    private static double ProcessStartToMainMs(long mainStarted)
    {
        using var process = Process.GetCurrentProcess();
        var sinceStart = DateTime.Now - process.StartTime;
        return sinceStart.TotalMilliseconds - Stopwatch.GetElapsedTime(mainStarted).TotalMilliseconds;
    }
}
