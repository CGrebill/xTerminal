using System.Diagnostics;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;

namespace XTerminal.Spikes.S06.Compiler;

/// <summary>The outcome of one compile.</summary>
/// <param name="Success">Whether an assembly was emitted.</param>
/// <param name="Assembly">The assembly bytes with an embedded portable PDB, or null.</param>
/// <param name="Diagnostics">Errors and warnings, one line each.</param>
/// <param name="Milliseconds">Parse, compile and emit time.</param>
public sealed record CompileResult(bool Success, byte[]? Assembly, IReadOnlyList<string> Diagnostics, double Milliseconds);

/// <summary>
/// Compiles script files into one assembly with <c>Microsoft.CodeAnalysis.CSharp</c> (architecture §9.3:
/// a compilation, not <c>CSharpScript</c>). One instance holds one reference set, as the app would.
/// </summary>
public sealed class ScriptCompiler
{
    // What ImplicitUsings gives a console project, so scripts read like ordinary .cs files.
    private const string _globalUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Threading;
        global using System.Threading.Tasks;
        """;

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private readonly MetadataReference[] _references;

    /// <summary>Initializes a new instance of the <see cref="ScriptCompiler"/> class.</summary>
    /// <param name="referencePaths">The assemblies scripts compile against.</param>
    public ScriptCompiler(IEnumerable<string> referencePaths)
    {
        _references = [.. referencePaths.Select(p => MetadataReference.CreateFromFile(p))];
    }

    /// <summary>Gets the Roslyn version, for the cache key. Reading it loads Roslyn.</summary>
    public static string CompilerVersion =>
        typeof(CSharpCompilation).Assembly.GetName().Version?.ToString() ?? "unknown";

    /// <summary>Compiles the given files into one assembly.</summary>
    /// <param name="assemblyName">The assembly name; unique per compiled version.</param>
    /// <param name="files">Path and text of each script file. The path is kept so exceptions show file and line.</param>
    /// <returns>The emitted bytes or the diagnostics.</returns>
    public CompileResult Compile(string assemblyName, IReadOnlyList<KeyValuePair<string, string>> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var stopwatch = Stopwatch.StartNew();
        var trees = new List<SyntaxTree>
        {
            CSharpSyntaxTree.ParseText(SourceText.From(_globalUsings, Encoding.UTF8), ParseOptions, "GlobalUsings.g.cs"),
        };
        var embedded = new List<EmbeddedText>();
        foreach (var file in files)
        {
            var text = SourceText.From(file.Value, Encoding.UTF8);
            trees.Add(CSharpSyntaxTree.ParseText(text, ParseOptions, file.Key));
            embedded.Add(EmbeddedText.FromSource(file.Key, text));
        }

        var options = new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            optimizationLevel: OptimizationLevel.Release,
            nullableContextOptions: NullableContextOptions.Enable,
            deterministic: true);
        var compilation = CSharpCompilation.Create(assemblyName, trees, _references, options);

        using var peStream = new MemoryStream();
        var emitResult = compilation.Emit(
            peStream,
            options: new EmitOptions(debugInformationFormat: DebugInformationFormat.Embedded),
            embeddedTexts: embedded);
        stopwatch.Stop();

        var diagnostics = emitResult.Diagnostics
            .Where(d => d.Severity >= DiagnosticSeverity.Warning)
            .Select(d => d.ToString())
            .ToList();
        return new CompileResult(
            emitResult.Success,
            emitResult.Success ? peStream.ToArray() : null,
            diagnostics,
            stopwatch.Elapsed.TotalMilliseconds);
    }
}
