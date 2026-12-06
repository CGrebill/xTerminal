using System.Collections;
using System.Diagnostics;

namespace XTerminal.Spikes.S07.Runner;

/// <summary>
/// Starts every child <c>dotnet</c> with a clean MSBuild environment (D-081 item 3). When the runner itself runs under
/// <c>dotnet run</c>, or from an MSBuild <c>Exec</c> task, it inherits variables that pin MSBuild and SDK resolution
/// to the SDK that started it (for example <c>MSBuildExtensionsPath=…/sdk/11.0.100</c>). A pinned SDK 10 build that
/// inherits them loads SDK 11's files (the owner's run printed <c>MSB4216</c> naming <c>sdk\11.0.100</c>).
/// </summary>
internal static class CleanEnvironment
{
    // Any MSBuild variable: the SDK sets MSBuildExtensionsPath, MSBuildSDKsPath, MSBUILDFAILONDRIVEENUMERATINGWILDCARD,
    // MSBuildLoadMicrosoftTargetsReadOnly, MSBUILDUSESERVER and _MSBUILDTLENABLED for its children; MSBUILD_EXE_PATH
    // and MSBuildStartupDirectory can come from other hosts. DOTNET_MSBUILD_SDK_RESOLVER_* override the SDK resolver.
    private static readonly string[] Prefixes = ["MSBUILD", "_MSBUILD", "DOTNET_MSBUILD_"];

    // The SDK sets DOTNET_HOST_PATH (and DOTNET_NUGET_SIGNATURE_VERIFICATION on Linux) for its children; MSBuild
    // reads DOTNET_EXPERIMENTAL_HOST_PATH as an override of the host path.
    private static readonly string[] Names = ["DOTNET_HOST_PATH", "DOTNET_EXPERIMENTAL_HOST_PATH", "DOTNET_NUGET_SIGNATURE_VERIFICATION"];

    /// <summary>False with <c>--inherit-env</c>: children inherit the runner's environment (reproduces the leak).</summary>
    public static bool Enabled { get; set; } = true;

    /// <summary>The variables of the runner's own environment that children don't get, sorted by name.</summary>
    public static IReadOnlyList<(string Name, string Value)> Removed()
    {
        var removed = new List<(string Name, string Value)>();
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            var name = (string)entry.Key;
            if (ShouldRemove(name))
            {
                removed.Add((name, (string?)entry.Value ?? string.Empty));
            }
        }

        return [.. removed.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Removes the MSBuild and SDK-pinning variables from <paramref name="start"/>'s environment.</summary>
    public static void Apply(ProcessStartInfo start)
    {
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_NOLOGO"] = "1";
        if (!Enabled)
        {
            return;
        }

        // The dictionary's comparer is case-sensitive on Linux; match the names case-insensitively by hand.
        foreach (var name in start.Environment.Keys.Where(ShouldRemove).ToList())
        {
            start.Environment.Remove(name);
        }
    }

    private static bool ShouldRemove(string name) =>
        Prefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase))
        || Names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
}
