using System.Reflection;

namespace XTerminal.Architecture.Tests;

/// <summary>The dependency rules of architecture §2.3, checked on the compiled assemblies.</summary>
public sealed class DependencyRuleTests
{
    private static readonly string[] ForbiddenInCore =
    [
        "Avalonia", "LLamaSharp", "Microsoft.CodeAnalysis", "StreamJsonRpc", "ModelContextProtocol",
        "XTerminal.Platform", "XTerminal.UI", "XTerminal.App", "XTerminal.Ai", "XTerminal.Rpc", "XTerminal.Scripting",
    ];

    [Theory]
    [InlineData("XTerminal.Core")]
    [InlineData("XTerminal.Extensibility")]
    public void Ui_free_assemblies_reference_no_forbidden_assembly(string assemblyName)
    {
        AssemblyName[] references = Assembly.Load(assemblyName).GetReferencedAssemblies();

        string[] violations = references
            .Select(r => r.Name ?? string.Empty)
            .Where(name => ForbiddenInCore.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void Extensibility_references_nothing_of_xterminal()
    {
        AssemblyName[] references = Assembly.Load("XTerminal.Extensibility").GetReferencedAssemblies();

        Assert.DoesNotContain(references, r => (r.Name ?? string.Empty).StartsWith("XTerminal.", StringComparison.Ordinal));
    }
}
