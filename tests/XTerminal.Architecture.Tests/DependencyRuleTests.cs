using System.Reflection;
using System.Xml.Linq;

namespace XTerminal.Architecture.Tests;

/// <summary>The dependency rules of architecture §2.3, checked on the compiled assemblies and on the projects.</summary>
public sealed class DependencyRuleTests
{
    /// <summary>The App assembly's name: <c>xTerminal.exe</c>.</summary>
    private static readonly string AppAssembly = "xTerminal";

    private static readonly string[] ForbiddenInCore =
    [
        "Avalonia", "LLamaSharp", "Microsoft.CodeAnalysis", "StreamJsonRpc", "ModelContextProtocol",
        "XTerminal.Platform", "XTerminal.UI", "XTerminal.App", "XTerminal.Ai", "XTerminal.Rpc", "XTerminal.Scripting",
        "XTerminal.Modules",
    ];

    /// <summary>What UI may reference: Core, the public API, Avalonia and the BCL (§2.2, §2.3).</summary>
    private static readonly string[] AllowedInUi =
    [
        "XTerminal.Core", "XTerminal.Extensibility", "Avalonia", "System",
    ];

    /// <summary>Every src assembly this test project compiles against.</summary>
    private static readonly string[] SrcAssemblies = ["XTerminal.Extensibility", "XTerminal.Core", "XTerminal.Modules", "XTerminal.UI", AppAssembly];

    [Theory]
    [InlineData("XTerminal.Core")]
    [InlineData("XTerminal.Extensibility")]
    [InlineData("XTerminal.Modules")]
    public void Ui_free_assemblies_reference_no_forbidden_assembly(string assemblyName)
    {
        AssemblyName[] references = Assembly.Load(assemblyName).GetReferencedAssemblies();

        string[] violations = references
            .Select(r => r.Name ?? string.Empty)
            .Where(name => name == AppAssembly || ForbiddenInCore.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void Extensibility_references_nothing_of_xterminal()
    {
        AssemblyName[] references = Assembly.Load("XTerminal.Extensibility").GetReferencedAssemblies();

        Assert.DoesNotContain(references, r => (r.Name ?? string.Empty).StartsWith("XTerminal.", StringComparison.Ordinal));
    }

    [Fact]
    public void Ui_references_only_core_extensibility_avalonia_and_the_runtime()
    {
        AssemblyName[] references = Assembly.Load("XTerminal.UI").GetReferencedAssemblies();

        string[] violations = references
            .Select(r => r.Name ?? string.Empty)
            .Where(name => !AllowedInUi.Any(allowed => name == allowed || name.StartsWith(allowed + ".", StringComparison.Ordinal)))
            .ToArray();

        Assert.Empty(violations);
        Assert.Contains(references, r => r.Name == "XTerminal.Core");
    }

    [Fact]
    public void Modules_reference_only_extensibility_and_the_runtime()
    {
        // Built-in modules prove the plugin API (§2.2, §2.3 rule 1, D-032): what a plugin may reference, and nothing more.
        AssemblyName[] references = Assembly.Load("XTerminal.Modules").GetReferencedAssemblies();

        string[] violations = references
            .Select(r => r.Name ?? string.Empty)
            .Where(name => name != "XTerminal.Extensibility"
                && !name.StartsWith("System", StringComparison.Ordinal)
                && !(name.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal) && name.EndsWith(".Abstractions", StringComparison.Ordinal)))
            .ToArray();

        Assert.Empty(violations);
        Assert.Contains(references, r => r.Name == "XTerminal.Extensibility");
    }

    [Fact]
    public void Modules_project_references_only_extensibility()
    {
        // The project file too: the compiler drops a reference nothing uses yet, so the compiled rule can't see it.
        XDocument project = XDocument.Load(Path.Combine(RepositoryRoot(), "src", "XTerminal.Modules", "XTerminal.Modules.csproj"));

        Assert.Equal(["XTerminal.Extensibility"], project.Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(((string?)r.Attribute("Include") ?? string.Empty).Replace('\\', '/'))));
        Assert.Empty(project.Descendants("PackageReference"));
    }

    [Fact]
    public void Core_has_no_platform_invoke()
    {
        // D-089 item 4: the file system adapter lives in Core on the condition that it is BCL only, no P/Invoke.
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        Assert.DoesNotContain(Assembly.Load("XTerminal.Core").GetTypes().SelectMany(t => t.GetMethods(all)),
            m => m.Attributes.HasFlag(MethodAttributes.PinvokeImpl));
    }

    [Fact]
    public void Only_app_references_modules_among_the_compiled_assemblies()
    {
        string[] referencing = SrcAssemblies
            .Where(name => Assembly.Load(name).GetReferencedAssemblies().Any(r => r.Name == "XTerminal.Modules"))
            .ToArray();

        Assert.Equal([AppAssembly], referencing);
    }

    [Fact]
    public void Only_app_references_modules_among_the_src_projects()
    {
        // Project files too, so a new src project that references Modules is caught before anything uses it.
        Assert.Equal(["XTerminal.App"], SrcProjectsReferencing("XTerminal.Modules"));
    }

    [Fact]
    public void Only_app_references_ui_among_the_compiled_assemblies()
    {
        string[] referencing = SrcAssemblies
            .Where(name => Assembly.Load(name).GetReferencedAssemblies().Any(r => r.Name == "XTerminal.UI"))
            .ToArray();

        Assert.Equal([AppAssembly], referencing);
    }

    [Fact]
    public void Only_app_references_ui_among_the_src_projects()
    {
        // Project files too, so a new src project that references UI is caught before anything uses it.
        Assert.Equal(["XTerminal.App"], SrcProjectsReferencing("XTerminal.UI"));
    }

    private static string[] SrcProjectsReferencing(string project)
    {
        string src = Path.Combine(RepositoryRoot(), "src");
        return Directory.EnumerateFiles(src, "*.csproj", SearchOption.AllDirectories)
            .Where(file => XDocument.Load(file).Descendants("ProjectReference")
                .Any(reference => ((string?)reference.Attribute("Include") ?? string.Empty).Replace('\\', '/')
                    .EndsWith("/" + project + ".csproj", StringComparison.OrdinalIgnoreCase)))
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "xTerminal.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("xTerminal.slnx not found above " + AppContext.BaseDirectory);
    }
}
