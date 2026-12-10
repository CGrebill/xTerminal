using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using XTerminal.Spikes.S06.Contracts;

namespace XTerminal.Spikes.S06.Host;

/// <summary>One collectible load context per compiled version (architecture §9.3).</summary>
internal sealed class ScriptLoadContext(string name) : AssemblyLoadContext(name, isCollectible: true)
{
    // Null: the API and the framework come from the default context, so IScriptCommand is one type.
    protected override Assembly? Load(AssemblyName assemblyName) => null;
}

/// <summary>Reference sets, cache keys, loading and running.</summary>
internal static class ScriptHost
{
    public static string ScriptsFolder => Path.Combine(AppContext.BaseDirectory, "scripts");

    /// <summary>The shipped reference assemblies: the runtime's ref pack plus the API's reference assembly.</summary>
    public static IReadOnlyList<string> ReferenceAssemblies() =>
        [.. Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "ref"), "*.dll").Order(StringComparer.Ordinal)];

    /// <summary>The implementation assemblies the running app has, without Roslyn and the spike's own assemblies.</summary>
    public static IReadOnlyList<string> ImplementationAssemblies()
    {
        var tpa = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        return [.. tpa
            .Where(p => !Path.GetFileName(p).StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal))
            .Where(p => !Path.GetFileName(p).StartsWith("S06.", StringComparison.Ordinal) || Path.GetFileName(p) == "S06.Contracts.dll")
            .Order(StringComparer.Ordinal)];
    }

    public static IReadOnlyList<string> References(string set) => set switch
    {
        "ref" => ReferenceAssemblies(),
        "impl" => ImplementationAssemblies(),
        _ => throw new ArgumentException($"Unknown reference set '{set}'; use ref or impl.", nameof(set)),
    };

    public static IReadOnlyList<KeyValuePair<string, string>> ReadScript(string fileName, string? marker = null)
    {
        var path = Path.Combine(ScriptsFolder, fileName);
        var text = File.ReadAllText(path);
        if (marker is not null)
        {
            text = text.Replace("VERSION_MARKER", marker, StringComparison.Ordinal);
        }

        return [new(path, text)];
    }

    /// <summary>
    /// The cache key of architecture §9.3: source hash, API version and compiler version. The compiler version is
    /// read from the file's version resource, which doesn't load Roslyn.
    /// </summary>
    public static string CacheKey(IReadOnlyList<KeyValuePair<string, string>> files)
    {
        var builder = new StringBuilder();
        foreach (var file in files)
        {
            builder.Append(file.Key).Append('\0').Append(file.Value).Append('\0');
        }

        builder.Append(typeof(IScriptCommand).Assembly.ManifestModule.ModuleVersionId).Append('\0');
        builder.Append(CompilerFileVersion());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())))[..32];
    }

    public static string CompilerFileVersion()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Microsoft.CodeAnalysis.CSharp.dll");
        return File.Exists(path) ? FileVersionInfo.GetVersionInfo(path).FileVersion ?? "unknown" : "missing";
    }

    public static ScriptLoadContext Load(byte[] assembly, string name, out Assembly loaded)
    {
        var context = new ScriptLoadContext(name);
        using var stream = new MemoryStream(assembly, writable: false);
        loaded = context.LoadFromStream(stream);
        return context;
    }

    public static IReadOnlyList<string> RunAll(Assembly assembly)
    {
        var output = new List<string>();
        foreach (var type in assembly.GetTypes().Where(t => typeof(IScriptCommand).IsAssignableFrom(t) && !t.IsAbstract))
        {
            var command = (IScriptCommand)Activator.CreateInstance(type)!;
            output.AddRange(command.RunAsync(new ScriptContext { Here = "/spike" }, CancellationToken.None).GetAwaiter().GetResult());
        }

        return output;
    }

    /// <summary>Loads, runs and unloads in a frame of its own, so no local keeps the context alive.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static WeakReference LoadRunUnload(byte[] assembly, string name, List<string> output)
    {
        var context = Load(assembly, name, out var loaded);
        output.AddRange(RunAll(loaded));
        context.Unload();
        return new WeakReference(context);
    }

    /// <summary>Collects until the context is gone or the attempts run out.</summary>
    /// <returns>The number of collections it took, or -1 if the context is still alive.</returns>
    public static int WaitForUnload(WeakReference reference, int attempts = 10)
    {
        for (var i = 1; i <= attempts; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if (!reference.IsAlive)
            {
                return i;
            }
        }

        return -1;
    }

    public static IReadOnlyList<string> LoadedAssemblyNames() =>
        [.. AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name ?? "?").Order(StringComparer.Ordinal)];

    public static bool RoslynLoaded() =>
        AppDomain.CurrentDomain.GetAssemblies().Any(a => (a.GetName().Name ?? string.Empty).StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal));
}
