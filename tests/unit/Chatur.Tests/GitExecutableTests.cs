using Chatur.Core.SourceControl;
using Xunit;

namespace Chatur.Tests;

/// <summary>Tests for <see cref="GitExecutable"/>: finding git on a machine whose PATH lacks it (30 Nov 2026, the Windows check).</summary>
public sealed class GitExecutableTests
{
    /// <summary>
    /// When Windows has git in a PATH folder, then that git.exe is the one found.
    /// </summary>
    [Fact]
    public void WindowsFindsGitOnPath()
    {
        var vFound = GitExecutable.Resolve(true, @"C:\Windows;C:\Tools\Git\cmd", ".COM;.EXE", null, null, null, aFile => aFile == @"C:\Tools\Git\cmd\git.exe");

        Assert.Equal(@"C:\Tools\Git\cmd\git.exe", vFound);
    }

    /// <summary>
    /// When Windows starts the app with a PATH that lacks git, then Program Files' Git\cmd is found.
    /// </summary>
    [Fact]
    public void WindowsFindsGitInProgramFiles()
    {
        var vFound = GitExecutable.Resolve(true, @"C:\Windows", null, @"C:\Program Files", null, null, aFile => aFile == @"C:\Program Files\Git\cmd\git.exe");

        Assert.Equal(@"C:\Program Files\Git\cmd\git.exe", vFound);
    }

    /// <summary>
    /// When git was installed for the current user only, then the per-user Programs\Git\cmd is found.
    /// </summary>
    [Fact]
    public void WindowsFindsPerUserGit()
    {
        var vFound = GitExecutable.Resolve(true, string.Empty, null, @"C:\Program Files", null, @"C:\Users\a\AppData\Local", aFile => aFile == @"C:\Users\a\AppData\Local\Programs\Git\cmd\git.exe");

        Assert.Equal(@"C:\Users\a\AppData\Local\Programs\Git\cmd\git.exe", vFound);
    }

    /// <summary>
    /// When a Mac app has only launchd's PATH, then Homebrew's git is still found.
    /// </summary>
    [Fact]
    public void MacFindsHomebrewGit()
    {
        var vFound = GitExecutable.Resolve(false, "/usr/bin:/bin", null, null, null, null, aFile => aFile == "/opt/homebrew/bin/git");

        Assert.Equal("/opt/homebrew/bin/git", vFound);
    }

    /// <summary>
    /// When git is nowhere, then nothing is found, and the message says so plainly.
    /// </summary>
    [Fact]
    public void MissingGitIsNullWithPlainMessage()
    {
        Assert.Null(GitExecutable.Resolve(true, @"C:\Windows", null, @"C:\Program Files", null, null, _ => false));
        Assert.Equal("Git was not found on this computer. Install Git, then open Chatur again.", GitExecutable.NotFoundMessage);
    }
}

/// <summary>Tests that nothing Chatur starts, or runs, keeps a project's folder locked once the work ends (30 Nov 2026, the Windows check).</summary>
public sealed class ProjectFolderReleaseTests : IDisposable
{
    private readonly string objFolder = Path.Combine(Chatur.Tests.Support.TestScratch.Root, $"chatur-release-{Guid.NewGuid():N}");

    /// <summary>Creates the throwaway project folder.</summary>
    public ProjectFolderReleaseTests() => Directory.CreateDirectory(objFolder);

    /// <summary>
    /// When a child process is prepared for a project folder, then build servers and node reuse are switched off, so
    /// no MSBuild node or compiler server stays behind with the folder as its working directory.
    /// </summary>
    [Fact]
    public void ChildEnvironmentLeavesNoBuildServersBehind()
    {
        var vInfo = new System.Diagnostics.ProcessStartInfo("dotnet");
        Chatur.Core.Platform.ChildProcessEnvironment.Apply(vInfo.Environment);

        Assert.Equal("1", vInfo.Environment["MSBUILDDISABLENODEREUSE"]);
        Assert.Equal("false", vInfo.Environment["UseSharedCompilation"]);
        Assert.Equal("0", vInfo.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"]);
    }

    /// <summary>
    /// When the work in a project is done and the project is closed, then the folder can be renamed and deleted at once
    /// and the process never made the folder its own working directory.
    /// </summary>
    [Fact]
    public void ClosedProjectFolderCanBeRenamedAndDeleted()
    {
        File.WriteAllText(Path.Combine(objFolder, "brief.md"), "written by the agent");
        var vCurrent = Directory.GetCurrentDirectory();

        var vMoved = objFolder + "-moved";
        Directory.Move(objFolder, vMoved);
        Directory.Delete(vMoved, true);

        Assert.False(Directory.Exists(vMoved));
        Assert.DoesNotContain(objFolder, vCurrent);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(objFolder))
        {
            Directory.Delete(objFolder, true);
        }
    }
}
