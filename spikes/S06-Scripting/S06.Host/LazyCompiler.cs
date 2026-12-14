using System.Runtime.CompilerServices;
using XTerminal.Spikes.S06.Compiler;

namespace XTerminal.Spikes.S06.Host;

/// <summary>What a compile produced, in host-owned types, so callers never touch S06.Compiler types.</summary>
internal sealed record CompileOutcome(bool Success, byte[]? Assembly, IReadOnlyList<string> Diagnostics, double Milliseconds);

/// <summary>
/// The lazy boundary. Only this class names S06.Compiler types, and every method is <c>NoInlining</c>, so the
/// runtime loads S06.Compiler and Roslyn the first time a compile is needed, never at startup.
/// </summary>
internal static class LazyCompiler
{
    private static object? _compiler;
    private static IReadOnlyList<string>? _references;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static CompileOutcome Compile(IReadOnlyList<string> references, string assemblyName, IReadOnlyList<KeyValuePair<string, string>> files)
    {
        if (_compiler is not ScriptCompiler compiler || !ReferenceEquals(_references, references))
        {
            compiler = new ScriptCompiler(references);
            _compiler = compiler;
            _references = references;
        }

        var result = compiler.Compile(assemblyName, files);
        return new CompileOutcome(result.Success, result.Assembly, result.Diagnostics, result.Milliseconds);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static string CompilerVersion() => ScriptCompiler.CompilerVersion;
}
