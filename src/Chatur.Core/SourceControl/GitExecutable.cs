namespace Chatur.Core.SourceControl;

/// <summary>
/// Finds the <c>git</c> executable the source-control module starts. A Windows app started from the Start menu or a
/// shortcut can run with a <c>PATH</c> that lacks Git's folder, and a Mac app started from Finder has only launchd's
/// four folders, so a bare <c>git</c> may not be found even though it is installed (30 Nov 2026, the Windows check).
/// Every machine fact comes in through the parameters so each branch is unit-tested anywhere.
/// </summary>
public static class GitExecutable
{
    /// <summary>What the module says when no git can be found, in the tool's own plain words.</summary>
    public const string NotFoundMessage = "Git was not found on this computer. Install Git, then open Chatur again.";

    private static readonly object LockObject = new();
    private static string? sResolved;

    /// <summary>
    /// The full path of git for this machine, resolved once and kept; a failed search is retried next time so installing
    /// git while Chatur runs is noticed.
    /// </summary>
    /// <returns>The path, or null when git cannot be found.</returns>
    public static string? ForThisMachine()
    {
        lock (LockObject)
        {
            if (sResolved is not null && File.Exists(sResolved))
            {
                return sResolved;
            }

            sResolved = Resolve(
                OperatingSystem.IsWindows(),
                Environment.GetEnvironmentVariable("PATH"),
                Environment.GetEnvironmentVariable("PATHEXT"),
                Environment.GetEnvironmentVariable("ProgramFiles"),
                Environment.GetEnvironmentVariable("ProgramFiles(x86)"),
                Environment.GetEnvironmentVariable("LOCALAPPDATA"),
                File.Exists);
            return sResolved;
        }
    }

    /// <summary>The search itself: the PATH first, then the places each installer puts git.</summary>
    /// <param name="aIsWindows">Whether this is Windows; any other machine is taken as a Mac or Linux.</param>
    /// <param name="aPath">The <c>PATH</c> value.</param>
    /// <param name="aPathExt">The <c>PATHEXT</c> value (Windows), or null for <c>.exe;.cmd;.bat</c>.</param>
    /// <param name="aProgramFiles">The Program Files folder, or null.</param>
    /// <param name="aProgramFilesX86">The Program Files (x86) folder, or null.</param>
    /// <param name="aLocalAppData">The local application-data folder, or null.</param>
    /// <param name="aFileExists">Whether a file exists; a seam so no disk is needed in a test.</param>
    /// <returns>The first existing candidate, or null.</returns>
    public static string? Resolve(
        bool aIsWindows,
        string? aPath,
        string? aPathExt,
        string? aProgramFiles,
        string? aProgramFilesX86,
        string? aLocalAppData,
        Func<string, bool> aFileExists)
    {
        foreach (var vCandidate in Candidates(aIsWindows, aPath, aPathExt, aProgramFiles, aProgramFilesX86, aLocalAppData))
        {
            if (aFileExists(vCandidate))
            {
                return vCandidate;
            }
        }

        return null;
    }

    private static IEnumerable<string> Candidates(
        bool aIsWindows, string? aPath, string? aPathExt, string? aProgramFiles, string? aProgramFilesX86, string? aLocalAppData)
    {
        var vSeparator = aIsWindows ? ';' : ':';
        var vExtensions = aIsWindows
            ? (string.IsNullOrWhiteSpace(aPathExt) ? ".exe;.cmd;.bat" : aPathExt)
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(aExtension => aExtension.ToLowerInvariant())
                .Prepend(".exe")
                .Distinct()
                .ToArray()
            : new[] { string.Empty };

        foreach (var vFolder in (aPath ?? string.Empty).Split(vSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            foreach (var vExtension in vExtensions)
            {
                yield return Join(aIsWindows, vFolder.Trim('"'), "git" + vExtension);
            }
        }

        if (aIsWindows)
        {
            foreach (var vRoot in new[] { aProgramFiles, aProgramFilesX86 }.Where(aRoot => !string.IsNullOrWhiteSpace(aRoot)))
            {
                yield return Join(true, vRoot!, "Git", "cmd", "git.exe");
                yield return Join(true, vRoot!, "Git", "bin", "git.exe");
            }

            if (!string.IsNullOrWhiteSpace(aLocalAppData))
            {
                yield return Join(true, aLocalAppData, "Programs", "Git", "cmd", "git.exe");
            }

            yield return @"C:\Program Files\Git\cmd\git.exe";
        }
        else
        {
            foreach (var vFolder in new[] { "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin" })
            {
                yield return vFolder + "/git";
            }
        }
    }

    private static string Join(bool aIsWindows, params string[] aParts)
    {
        var vSeparator = aIsWindows ? '\\' : '/';
        return string.Join(vSeparator, aParts.Select((aPart, aIndex) => aIndex == 0 ? aPart.TrimEnd('\\', '/') : aPart.Trim('\\', '/')));
    }
}
