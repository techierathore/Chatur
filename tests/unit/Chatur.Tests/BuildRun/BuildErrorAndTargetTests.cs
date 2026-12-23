using Chatur.Core.BuildRun;
using Chatur.Core.Platform;
using Chatur.Tests.Support;
using Dapper;
using Xunit;

namespace Chatur.Tests.BuildRun;

/// <summary>Which build lines are errors with a file and line (REQ-UI-016), and which targets this machine can build (REQ-UI-011).</summary>
public sealed class BuildErrorAndTargetTests : MigratedDatabaseFixture
{
    private readonly string objRoot = Path.Combine(TestScratch.Root, $"build-errors-{Guid.NewGuid():N}");

    /// <summary>When the path of the failing file holds brackets of its own, then the error is still read with its file and line.</summary>
    [Fact(DisplayName = "REQ-UI-016 an error in a folder with brackets in its name is listed with its file and line")]
    public void ErrorInBracketedFolder()
    {
        var vRoot = Path.Combine(objRoot, "App (copy)");
        var vError = BuildRunActions.ParseBuildError(
            $"{Path.Combine(vRoot, "Sub (2)", "Program.cs")}(3,5): error CS1002: ; expected [{Path.Combine(vRoot, "App.csproj")}]", vRoot);

        Assert.NotNull(vError);
        Assert.Equal("Sub (2)/Program.cs", vError.FilePath);
        Assert.Equal(3, vError.Line);
        Assert.Equal("; expected", vError.Message);
        Assert.Null(BuildRunActions.ParseBuildError("Program.cs(3,5): warning CS0168: unused", vRoot));
    }

    /// <summary>
    /// When a folder holds a project whose one target framework is Windows only, then on any other machine it is offered
    /// as unavailable, and the plain project beside it stays choosable.
    /// </summary>
    [Fact(DisplayName = "REQ-UI-011 a single-framework Windows project is unavailable on a machine that is not Windows")]
    public async Task SingleWindowsFrameworkIsUnavailableElsewhere()
    {
        Directory.CreateDirectory(objRoot);
        File.WriteAllText(Path.Combine(objRoot, "Desk.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0-windows</TargetFramework></PropertyGroup></Project>");
        Directory.CreateDirectory(Path.Combine(objRoot, "tests"));
        File.WriteAllText(Path.Combine(objRoot, "tests", "Desk.Tests.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup><ItemGroup><PackageReference Include=\"Microsoft.NET.Test.Sdk\" /></ItemGroup></Project>");
        using var vConnection = OpenSqlite();
        var vProject = (int)await vConnection.ExecuteScalarAsync<long>(
            "INSERT INTO Project (Name, Path, Kind) VALUES ('Desk', @objRoot, 'Folder'); SELECT last_insert_rowid();", new { objRoot });

        var vTargets = await new BuildRunActions(CreateFactory(), new NoLauncher()).TargetsAsync(vProject);

        Assert.All(vTargets.Where(t => !t.IsTest), t => Assert.Equal(OperatingSystem.IsWindows(), t.IsAvailableOnThisMachine));
        Assert.True(vTargets.Single(t => t.IsTest).IsAvailableOnThisMachine);
    }

    private sealed class NoLauncher : IProcessLauncher
    {
        public Task OpenWithDefaultAppAsync(string aFilePath, CancellationToken aCt = default) => Task.CompletedTask;

        public Task OpenBrowserAsync(string aUrl, CancellationToken aCt = default) => Task.CompletedTask;

        public Task<int> RunAsync(string aCommand, string aArguments, string aWorkingDirectory, Action<string> aOnOutputLine, CancellationToken aCt = default) => Task.FromResult(0);
    }
}
