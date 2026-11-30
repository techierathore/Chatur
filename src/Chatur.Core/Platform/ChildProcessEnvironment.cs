namespace Chatur.Core.Platform;

/// <summary>
/// The environment every child process Chatur starts in a project's folder runs with, so nothing it starts outlives it
/// holding that folder. On Windows a folder is locked while any process has it as its working directory; a
/// <c>dotnet build</c> leaves MSBuild worker nodes, the Razor and compiler servers running for minutes, and they keep
/// the project's folder as theirs, so the folder cannot be renamed or deleted after the work ends (30 Nov 2026, the
/// analyst test's cleanup on Windows).
/// </summary>
public static class ChildProcessEnvironment
{
    /// <summary>The variables that make a build leave nothing behind.</summary>
    public static readonly IReadOnlyDictionary<string, string> NoLingeringServers = new Dictionary<string, string>
    {
        ["MSBUILDDISABLENODEREUSE"] = "1",
        ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0",
        ["UseSharedCompilation"] = "false",
        ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
        ["DOTNET_NOLOGO"] = "1",
    };

    /// <summary>Sets <see cref="NoLingeringServers"/> on a child's environment, over whatever it inherited.</summary>
    /// <param name="aEnvironment">The start info's <c>Environment</c>.</param>
    public static void Apply(IDictionary<string, string?> aEnvironment)
    {
        foreach (var vPair in NoLingeringServers)
        {
            aEnvironment[vPair.Key] = vPair.Value;
        }
    }
}
