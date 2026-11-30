using Chatur.Core.Actions;
using Chatur.Core.Browsers;
using Chatur.Tests.Support;
using Xunit;

namespace Chatur.Tests.Browsers;

/// <summary>
/// The browser kept for each project and used to open it (REQ-UI-135, REQ-UI-136, REQ-FN-556), over a real migrated database
/// and a catalog of fixed browsers, so no real browser is ever started.
/// </summary>
public sealed class BrowserActionsTests : MigratedDatabaseFixture
{
    private static readonly BrowserInfo Safari = new("com.apple.Safari", "Safari", BrowserKind.MacApp, "/Applications/Safari.app");
    private static readonly BrowserInfo Chrome = new("com.google.Chrome", "Google Chrome", BrowserKind.MacApp, "/Applications/Google Chrome.app");

    /// <summary>When no choice was made, then the list starts with Default browser and Default browser is the chosen one.</summary>
    [Fact(DisplayName = "REQ-UI-134 with no choice made Default browser is the chosen one")]
    public async Task NothingChosenIsDefault()
    {
        var vActions = Actions([Safari, Chrome], out _);

        var vChoice = await vActions.ListAsync(CreateProject("A", "/a"));

        Assert.Equal(["Default browser", "Safari", "Google Chrome"], vChoice.Browsers.Select(b => b.Name).ToArray());
        Assert.Equal(BrowserInfo.DefaultId, vChoice.ChosenId);
    }

    /// <summary>
    /// When a browser is set for one project, then that project lists it as chosen, another project still has Default browser,
    /// and a new set of actions over the same database (a restart) still has it.
    /// </summary>
    [Fact(DisplayName = "REQ-UI-136 the choice is kept for its project only and survives a restart")]
    public async Task ChoiceIsKeptPerProject()
    {
        var vFirst = CreateProject("A", "/a");
        var vSecond = CreateProject("B", "/b");
        Assert.True(await Actions([Safari, Chrome], out _).SetAsync(vFirst, Chrome.Id));

        var vAgain = Actions([Safari, Chrome], out _);
        Assert.Equal(Chrome.Id, (await vAgain.ListAsync(vFirst)).ChosenId);
        Assert.Equal(BrowserInfo.DefaultId, (await vAgain.ListAsync(vSecond)).ChosenId);

        Assert.True(await vAgain.SetAsync(vFirst, Safari.Id));
        Assert.Equal(Safari.Id, (await vAgain.ListAsync(vFirst)).ChosenId);
    }

    /// <summary>When an id that this computer does not have is set, then it is refused and nothing is kept.</summary>
    [Fact(DisplayName = "REQ-UI-135 a browser this computer does not have is refused")]
    public async Task UnknownBrowserIsRefused()
    {
        var vProject = CreateProject("A", "/a");
        var vActions = Actions([Safari], out _);

        Assert.False(await vActions.SetAsync(vProject, "org.example.nothing"));
        Assert.Equal(BrowserInfo.DefaultId, (await vActions.ListAsync(vProject)).ChosenId);
    }

    /// <summary>When the kept browser is no longer installed, then Default browser is the chosen one and is what opens.</summary>
    [Fact(DisplayName = "REQ-UI-136 a kept browser that is gone falls back to Default browser")]
    public async Task GoneBrowserFallsBack()
    {
        var vProject = CreateProject("A", "/a");
        await Actions([Safari, Chrome], out _).SetAsync(vProject, Chrome.Id);

        var vWithout = Actions([Safari], out var vLaunches);
        Assert.Equal(BrowserInfo.DefaultId, (await vWithout.ListAsync(vProject)).ChosenId);
        var vOpened = await vWithout.OpenAsync(vProject, "http://localhost:5000");

        Assert.Equal(BrowserKind.SystemDefault, vOpened.Kind);
        Assert.Equal(("http://localhost:5000", BrowserInfo.DefaultId), Assert.Single(vLaunches));
    }

    /// <summary>When Run opens the address for a project with a chosen browser, then that browser, and only that one, is asked to open it.</summary>
    [Fact(DisplayName = "REQ-FN-556 the address opens in the browser chosen for the project")]
    public async Task OpensInTheChosenBrowser()
    {
        var vProject = CreateProject("A", "/a");
        var vActions = Actions([Safari, Chrome], out var vLaunches);
        await vActions.SetAsync(vProject, Chrome.Id);

        var vOpened = await vActions.OpenAsync(vProject, "http://localhost:5170/swagger");

        Assert.Equal(Chrome.Id, vOpened.Id);
        Assert.Equal(("http://localhost:5170/swagger", Chrome.Id), Assert.Single(vLaunches));
    }

    /// <summary>
    /// When a web project is run and a browser is chosen for it, then Output says it is opening the address and the launch goes
    /// to that browser, not to the computer's default launcher.
    /// </summary>
    [Fact(DisplayName = "REQ-FN-556 Run opens a web project in the chosen browser and not in the default")]
    public async Task RunUsesTheChosenBrowser()
    {
        var vRoot = Path.Combine(TestScratch.Root, $"browser-run-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(vRoot, "Web", "Properties"));
        File.WriteAllText(Path.Combine(vRoot, "Web", "Web.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk.Web\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
        File.WriteAllText(Path.Combine(vRoot, "App.sln"), "Microsoft Visual Studio Solution File, Format Version 12.00\nProject(\"{9A19103F-16F7-4668-BE54-9A1E7A4F7556}\") = \"Web\", \"Web\\Web.csproj\", \"{11111111-1111-1111-1111-111111111111}\"\nEndProject\n");
        try
        {
            var vProject = CreateProject("App", Path.Combine(vRoot, "App.sln"));
            var vBrowsers = Actions([Safari, Chrome], out var vLaunches);
            var vLauncher = new ListeningLauncher();
            var vRun = new Chatur.Core.BuildRun.BuildRunActions(CreateFactory(), vLauncher, vBrowsers);
            var vTarget = Assert.Single(await vRun.TargetsAsync(vProject));
            Assert.True(vTarget.IsWeb);
            await vBrowsers.SetAsync(vProject, Chrome.Id);

            await vRun.RunAsync(vProject, vTarget.RunTargetId);
            var vLines = new List<OutputLine>();
            using var vCts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            await foreach (var vLine in vRun.StreamOutputAsync(vProject, vCts.Token))
            {
                vLines.Add(vLine);
                if (vLine.Text.StartsWith("Process exited", StringComparison.Ordinal))
                {
                    break;
                }
            }

            Assert.Contains(vLines, l => l.Text == "Opening http://localhost:5199 in the browser");
            await Task.Delay(200);
            Assert.Equal(("http://localhost:5199", Chrome.Id), Assert.Single(vLaunches));
            Assert.Empty(vLauncher.Opened);
        }
        finally
        {
            Directory.Delete(vRoot, recursive: true);
        }
    }

    /// <summary>When a non-web project's targets are listed, then none of them is a web project, so no browser list is offered.</summary>
    [Fact(DisplayName = "REQ-UI-134 a console project is not a web project")]
    public async Task ConsoleIsNotWeb()
    {
        var vRoot = Path.Combine(TestScratch.Root, $"browser-console-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(vRoot, "Tool"));
        File.WriteAllText(Path.Combine(vRoot, "Tool", "Tool.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>");
        File.WriteAllText(Path.Combine(vRoot, "App.sln"), "Microsoft Visual Studio Solution File, Format Version 12.00\nProject(\"{9A19103F-16F7-4668-BE54-9A1E7A4F7556}\") = \"Tool\", \"Tool\\Tool.csproj\", \"{22222222-2222-2222-2222-222222222222}\"\nEndProject\n");
        try
        {
            var vProject = CreateProject("App", Path.Combine(vRoot, "App.sln"));
            var vRun = new Chatur.Core.BuildRun.BuildRunActions(CreateFactory(), new ListeningLauncher());

            var vTarget = Assert.Single(await vRun.TargetsAsync(vProject));

            Assert.False(vTarget.IsWeb);
        }
        finally
        {
            Directory.Delete(vRoot, recursive: true);
        }
    }

    private BrowserActions Actions(BrowserInfo[] aInstalled, out List<(string Url, string BrowserId)> aLaunches)
    {
        var vLaunches = new List<(string, string)>();
        aLaunches = vLaunches;
        var vCatalog = new FixedCatalog([BrowserInfo.SystemDefault(), .. aInstalled]);
        return new BrowserActions(CreateFactory(), vCatalog, new RecordingLauncher(vLaunches));
    }

    private sealed class FixedCatalog(IReadOnlyList<BrowserInfo> aList) : IBrowserCatalog
    {
        public IReadOnlyList<BrowserInfo> List() => aList;
    }

    private sealed class RecordingLauncher(List<(string, string)> aLaunches) : IBrowserLauncher
    {
        public Task OpenAsync(string aUrl, BrowserInfo aBrowser, CancellationToken aCt = default)
        {
            lock (aLaunches)
            {
                aLaunches.Add((aUrl, aBrowser.Id));
            }

            return Task.CompletedTask;
        }
    }

    /// <summary>Answers every build with success and every run with a web program that is listening on port 5199.</summary>
    private sealed class ListeningLauncher : Chatur.Core.Platform.IProcessLauncher
    {
        public List<string> Opened { get; } = [];

        public Task OpenWithDefaultAppAsync(string aFilePath, CancellationToken aCt = default) => Task.CompletedTask;

        public Task OpenBrowserAsync(string aUrl, CancellationToken aCt = default)
        {
            Opened.Add(aUrl);
            return Task.CompletedTask;
        }

        public Task<int> RunAsync(string aCommand, string aArguments, string aWorkingDirectory, Action<string> aOnOutputLine, CancellationToken aCt = default)
        {
            if (aArguments.StartsWith("run", StringComparison.Ordinal))
            {
                aOnOutputLine("Now listening on: http://localhost:5199");
            }

            return Task.FromResult(0);
        }
    }
}
