using System.Reflection;

namespace XTerminal.Modules;

/// <summary>The built-in modules ship with the app, so they share its assembly's version.</summary>
internal static class ModuleVersion
{
    public static string Current { get; } =
        typeof(ModuleVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
}
