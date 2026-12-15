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
    private static readonly string[] SrcAssemblies =
        ["XTerminal.Extensibility", "XTerminal.Core", "XTerminal.Modules", "XTerminal.UI", "XTerminal.Platform.Windows", AppAssembly];

    private const BindingFlags _allMethods = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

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
        Assert.Empty(NativeMethods("XTerminal.Core"));
    }

    [Theory]
    [InlineData("XTerminal.Extensibility")]
    [InlineData("XTerminal.Core")]
    [InlineData("XTerminal.Modules")]
    [InlineData("XTerminal.UI")]
    [InlineData("xTerminal")]
    public void Only_platform_windows_declares_native_methods(string assemblyName)
    {
        // §2.2: Platform.Windows is the only place with Win32 P/Invoke.
        Assert.Empty(NativeMethods(assemblyName));
    }

    [Fact]
    public void Platform_windows_declares_native_methods()
    {
        // So the rule above can't pass because the check finds nothing anywhere (LibraryImport generates the stubs).
        Assert.NotEmpty(NativeMethods("XTerminal.Platform.Windows"));
    }

    [Fact]
    public void Platform_windows_references_only_core_extensibility_and_the_runtime()
    {
        AssemblyName[] references = Assembly.Load("XTerminal.Platform.Windows").GetReferencedAssemblies();

        string[] violations = references
            .Select(r => r.Name ?? string.Empty)
            .Where(name => name is not ("XTerminal.Core" or "XTerminal.Extensibility")
                && !name.StartsWith("System", StringComparison.Ordinal)
                && !name.StartsWith("Microsoft.Win32", StringComparison.Ordinal))
            .ToArray();

        Assert.Empty(violations);
        Assert.Contains(references, r => r.Name == "XTerminal.Core");
    }

    [Fact]
    public void Only_app_references_platform_windows_among_the_compiled_assemblies()
    {
        string[] referencing = SrcAssemblies
            .Where(name => Assembly.Load(name).GetReferencedAssemblies().Any(r => r.Name == "XTerminal.Platform.Windows"))
            .ToArray();

        Assert.Equal([AppAssembly], referencing);
    }

    [Fact]
    public void Only_app_references_platform_windows_among_the_src_projects()
    {
        Assert.Equal(["XTerminal.App"], SrcProjectsReferencing("XTerminal.Platform.Windows"));
    }

    [Fact]
    public void Platform_windows_project_references_only_core()
    {
        // §2.3: Platform.Windows → Core. The project file too, so a reference nothing uses yet is caught.
        XDocument project = XDocument.Load(Path.Combine(RepositoryRoot(), "src", "XTerminal.Platform.Windows", "XTerminal.Platform.Windows.csproj"));

        Assert.Equal(["XTerminal.Core"], project.Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(((string?)r.Attribute("Include") ?? string.Empty).Replace('\\', '/'))));
        Assert.Empty(project.Descendants("PackageReference"));
    }

    [Theory]
    [InlineData("XTerminal.Extensibility")]
    [InlineData("XTerminal.Core")]
    [InlineData("XTerminal.Modules")]
    [InlineData("XTerminal.UI")]
    public void Only_platform_windows_starts_processes(string assemblyName)
    {
        // Build plan 6.4: no shell-open code anywhere else; AGENTS.md rule 4: processes go through ctx.Processes.
        Assert.DoesNotContain(Assembly.Load(assemblyName).GetReferencedAssemblies(), r => r.Name == "System.Diagnostics.Process");
    }

    private static MethodInfo[] NativeMethods(string assemblyName) =>
        [.. Assembly.Load(assemblyName).GetTypes().SelectMany(t => t.GetMethods(_allMethods)).Where(m => m.Attributes.HasFlag(MethodAttributes.PinvokeImpl))];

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

    [Fact]
    public void Helpers_project_references_nothing()
    {
        // §2.2 code X: the helper exe loads nothing from the app; it is the one other place with P/Invoke (build plan 7.4).
        XDocument project = HelpersProject();

        Assert.Empty(project.Descendants("ProjectReference"));
        Assert.Empty(project.Descendants("PackageReference"));
    }

    [Fact]
    public void No_src_project_references_the_helpers()
    {
        Assert.Empty(SrcProjectsReferencing("XTerminal.Helpers"));
    }

    [Fact]
    public void Helpers_are_published_native_aot()
    {
        // Only the helper exes are NativeAOT (§2.3).
        XDocument project = HelpersProject();

        Assert.Equal("true", project.Descendants("PublishAot").Select(e => e.Value.Trim()).SingleOrDefault(), StringComparer.OrdinalIgnoreCase);
        Assert.Equal("xterminal-bridge", project.Descendants("AssemblyName").Select(e => e.Value.Trim()).SingleOrDefault());
        string[] others = Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(file => !file.EndsWith("XTerminal.Helpers.csproj", StringComparison.Ordinal)
                && XDocument.Load(file).Descendants("PublishAot").Any(e => e.Value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        Assert.Empty(others);
    }

    private static XDocument HelpersProject() =>
        XDocument.Load(Path.Combine(RepositoryRoot(), "src", "XTerminal.Helpers", "XTerminal.Helpers.csproj"));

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
