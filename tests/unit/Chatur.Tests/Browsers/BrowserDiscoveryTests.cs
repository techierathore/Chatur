using Chatur.Core.Browsers;
using Chatur.Tests.Support;
using Xunit;

namespace Chatur.Tests.Browsers;

/// <summary>
/// Which browsers a computer has (REQ-UI-134): the Mac's from the applications' own Info.plist files, Windows' from the
/// registry through a seam, so both are read the same way on any machine the tests run on.
/// </summary>
public sealed class BrowserDiscoveryTests : IDisposable
{
    private readonly string objRoot = Path.Combine(TestScratch.Root, $"browsers-{Guid.NewGuid():N}");

    /// <summary>Makes the scratch folder.</summary>
    public BrowserDiscoveryTests()
    {
        Directory.CreateDirectory(objRoot);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            Directory.Delete(objRoot, recursive: true);
        }
        catch (IOException)
        {
            // left for the next clean of bin
        }
    }

    /// <summary>
    /// When the application folders hold two browsers, a text editor, a plain app and an app that only handles web addresses (a
    /// screen recorder), then the browsers are found by http, https and HTML documents together, named as their Info.plist names them.
    /// </summary>
    [Fact(DisplayName = "REQ-UI-134 a Mac application that declares http is a browser and others are not")]
    public void MacFindsByScheme()
    {
        var vApps = Path.Combine(objRoot, "Applications");
        WriteApp(vApps, "Safari", "com.apple.Safari", "Safari", null, ["http", "https", "file"], true);
        WriteApp(vApps, "Google Chrome", "com.google.Chrome", "Chrome", "Google Chrome", ["HTTP", "HTTPS"], true);
        WriteApp(vApps, "Snagit", "com.techsmith.snagit", "Snagit", null, ["http", "https"], false);
        WriteApp(vApps, "BBEdit", "com.barebones.bbedit", "BBEdit", null, ["bbedit"]);
        WriteApp(vApps, "Plain", "com.example.plain", "Plain", null, []);

        var vFound = new MacBrowserDiscovery([vApps, Path.Combine(objRoot, "NoSuchFolder")], new InfoPlistReader(), null).Installed();

        Assert.Equal(["com.apple.Safari", "com.google.Chrome"], vFound.Select(b => b.Id).Order().ToArray());
        Assert.Equal("Google Chrome", vFound.Single(b => b.Id == "com.google.Chrome").Name);
        Assert.Equal("Safari", vFound.Single(b => b.Id == "com.apple.Safari").Name);
        Assert.All(vFound, b => Assert.Equal(BrowserKind.MacApp, b.Kind));
        Assert.Equal(Path.Combine(vApps, "Safari.app"), vFound.Single(b => b.Id == "com.apple.Safari").Command);
    }

    /// <summary>
    /// When the same browser is in both /Applications and ~/Applications, then it is listed once, from the first folder.
    /// </summary>
    [Fact(DisplayName = "REQ-UI-134 a browser installed in two folders is listed once")]
    public void MacListsACopyOnce()
    {
        var vSystem = Path.Combine(objRoot, "Applications");
        var vUser = Path.Combine(objRoot, "UserApplications");
        WriteApp(vSystem, "Firefox", "org.mozilla.firefox", "Firefox", null, ["http", "https"], true);
        WriteApp(vUser, "Firefox", "org.mozilla.firefox", "Firefox", null, ["http", "https"], true);

        var vFound = new MacBrowserDiscovery([vSystem, vUser], new InfoPlistReader(), null).Installed();

        var vOne = Assert.Single(vFound);
        Assert.StartsWith(vSystem, vOne.Command, StringComparison.Ordinal);
    }

    /// <summary>
    /// When a binary property list is read (most applications ship one), then the system's plutil converts it and the
    /// scheme and name are found the same way; skipped where plutil is not there (any machine but a Mac).
    /// </summary>
    [Fact(DisplayName = "REQ-UI-134 a binary Info.plist is read through plutil")]
    public void MacReadsBinaryPlist()
    {
        if (!File.Exists("/usr/bin/plutil"))
        {
            // Not a Mac: the XML form above is the one this machine can read; stated, not silently skipped.
            Assert.False(OperatingSystem.IsMacOS());
            return;
        }

        var vApps = Path.Combine(objRoot, "Binary");
        var vBundle = WriteApp(vApps, "Arc", "company.thebrowser.Browser", "Arc", null, ["http", "https"], true);
        var vPlist = Path.Combine(vBundle, "Contents", "Info.plist");
        var vConvert = System.Diagnostics.Process.Start("/usr/bin/plutil", ["-convert", "binary1", vPlist]);
        vConvert!.WaitForExit();
        Assert.StartsWith("bplist", System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(vPlist), 0, 6), StringComparison.Ordinal);

        var vFound = Assert.Single(new MacBrowserDiscovery([vApps], new InfoPlistReader(), null).Installed());

        Assert.Equal("company.thebrowser.Browser", vFound.Id);
        Assert.Equal("Arc", vFound.Name);
    }

    /// <summary>
    /// When LaunchServices' preferences name a handler for http, then its bundle identifier is the computer's default.
    /// </summary>
    [Fact(DisplayName = "REQ-UI-134 the http handler in the LaunchServices preferences is the default")]
    public void MacReadsDefaultHandler()
    {
        const string Json = """{"LSHandlers":[{"LSHandlerContentType":"public.html","LSHandlerRoleAll":"com.apple.safari"},{"LSHandlerURLScheme":"https","LSHandlerRoleAll":"com.google.chrome"},{"LSHandlerURLScheme":"http","LSHandlerRoleAll":"com.google.chrome"}]}""";

        Assert.Equal("com.google.chrome", MacBrowserDiscovery.DefaultBundleIdFromLaunchServices(Json));
        Assert.Null(MacBrowserDiscovery.DefaultBundleIdFromLaunchServices("""{"LSHandlers":[]}"""));
        Assert.Null(MacBrowserDiscovery.DefaultBundleIdFromLaunchServices("not json"));
    }

    /// <summary>
    /// When a discovery names the computer's default and some browsers, then the list starts with Default browser, saying
    /// which browser it is now, and the rest follow by name.
    /// </summary>
    [Fact(DisplayName = "REQ-UI-134 the list starts with Default browser then the installed ones by name")]
    public void CatalogPutsDefaultFirst()
    {
        var vList = BrowserCatalog.Build(new FixedBrowsers(
            [new BrowserInfo("b", "Safari", BrowserKind.MacApp, "/a/Safari.app"), new BrowserInfo("a", "Arc", BrowserKind.MacApp, "/a/Arc.app")],
            "B"));

        Assert.Equal(["Default browser", "Arc", "Safari"], vList.Select(b => b.Name).ToArray());
        Assert.Equal(BrowserInfo.DefaultId, vList[0].Id);
        Assert.Equal("Safari", vList[0].Detail);
        Assert.Equal(BrowserKind.SystemDefault, vList[0].Kind);
    }

    /// <summary>When a computer has no discovery or finds nothing, then the list is Default browser alone.</summary>
    [Fact(DisplayName = "REQ-UI-134 a computer with no browsers found still lists Default browser")]
    public void CatalogWithNothingFound()
    {
        Assert.Equal(["Default browser"], BrowserCatalog.Build(null).Select(b => b.Name).ToArray());
        Assert.Equal(["Default browser"], BrowserCatalog.Build(new FixedBrowsers([], null)).Select(b => b.Name).ToArray());
    }

    /// <summary>
    /// When the registry holds Chrome machine-wide, Edge for this user, Firefox in the 32-bit view and a key whose program
    /// is gone, then each program that is there is found once with its name and its exe path, quotes and arguments removed.
    /// </summary>
    [Fact(DisplayName = "REQ-UI-134 Windows browsers are read from the Start menu internet keys")]
    public void WindowsReadsStartMenuInternet()
    {
        var vRegistry = new FakeRegistry();
        vRegistry.Add(RegistryHive.LocalMachine, @"SOFTWARE\Clients\StartMenuInternet\Google Chrome", "Google Chrome");
        vRegistry.Add(RegistryHive.LocalMachine, @"SOFTWARE\Clients\StartMenuInternet\Google Chrome\shell\open\command", "\"C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe\"");
        vRegistry.Add(RegistryHive.CurrentUser, @"SOFTWARE\Clients\StartMenuInternet\Microsoft Edge", "Microsoft Edge");
        vRegistry.Add(RegistryHive.CurrentUser, @"SOFTWARE\Clients\StartMenuInternet\Microsoft Edge\shell\open\command", "\"C:\\Edge\\msedge.exe\" --profile-directory=Default");
        vRegistry.Add(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Clients\StartMenuInternet\FIREFOX.EXE", "Mozilla Firefox");
        vRegistry.Add(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Clients\StartMenuInternet\FIREFOX.EXE\shell\open\command", "C:\\Program Files\\Mozilla Firefox\\firefox.exe -osint -url \"%1\"");
        vRegistry.Add(RegistryHive.LocalMachine, @"SOFTWARE\Clients\StartMenuInternet\Gone", "Gone Browser");
        vRegistry.Add(RegistryHive.LocalMachine, @"SOFTWARE\Clients\StartMenuInternet\Gone\shell\open\command", "\"C:\\Nowhere\\gone.exe\"");
        var vGone = "C:\\Nowhere\\gone.exe";

        var vFound = new WindowsBrowserDiscovery(vRegistry, aPath => !string.Equals(aPath, vGone, StringComparison.OrdinalIgnoreCase)).Installed();

        Assert.Equal(["Google Chrome", "Microsoft Edge", "Mozilla Firefox"], vFound.Select(b => b.Name).Order().ToArray());
        Assert.Equal("C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe", vFound.Single(b => b.Name == "Google Chrome").Command);
        Assert.Equal("C:\\Edge\\msedge.exe", vFound.Single(b => b.Name == "Microsoft Edge").Command);
        Assert.Equal("C:\\Program Files\\Mozilla Firefox\\firefox.exe", vFound.Single(b => b.Name == "Mozilla Firefox").Command);
        Assert.All(vFound, b => Assert.Equal(BrowserKind.WindowsExe, b.Kind));
    }

    /// <summary>
    /// When the user's http UserChoice names a ProgId that one browser lists under its URLAssociations, then that browser's key
    /// is the default; with no such listing the ProgId's own name tells the family.
    /// </summary>
    [Fact(DisplayName = "REQ-UI-134 the Windows default is the browser that handles the UserChoice ProgId")]
    public void WindowsReadsDefault()
    {
        var vRegistry = new FakeRegistry();
        vRegistry.Add(RegistryHive.LocalMachine, @"SOFTWARE\Clients\StartMenuInternet\Google Chrome", "Google Chrome");
        vRegistry.Add(RegistryHive.LocalMachine, @"SOFTWARE\Clients\StartMenuInternet\Google Chrome\shell\open\command", "\"C:\\c\\chrome.exe\"");
        vRegistry.Add(RegistryHive.LocalMachine, @"SOFTWARE\Clients\StartMenuInternet\Google Chrome\Capabilities\URLAssociations", null, ("http", "ChromeHTML"));
        vRegistry.Add(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice", null, ("ProgId", "ChromeHTML"));

        var vDiscovery = new WindowsBrowserDiscovery(vRegistry, _ => true);
        Assert.Equal("Google Chrome", vDiscovery.DefaultId());
        Assert.Equal(["Default browser", "Google Chrome"], BrowserCatalog.Build(vDiscovery).Select(b => b.Name).ToArray());
        Assert.Equal("Google Chrome", BrowserCatalog.Build(vDiscovery)[0].Detail);

        Assert.Equal("Microsoft Edge", WindowsBrowserDiscovery.ProgIdFamily("MSEdgeHTM"));
        Assert.Equal("Firefox", WindowsBrowserDiscovery.ProgIdFamily("FirefoxURL-308046B0AF4A39CB"));
        Assert.Null(WindowsBrowserDiscovery.ProgIdFamily("SomethingElse"));
        Assert.Null(new WindowsBrowserDiscovery(new FakeRegistry(), _ => true).DefaultId());
    }

    /// <summary>When a command line is quoted, unquoted or empty, then the exe path is what comes before its arguments.</summary>
    [Fact(DisplayName = "REQ-UI-134 the program is cut out of a shell open command")]
    public void WindowsCutsTheExePath()
    {
        Assert.Equal("C:\\a b\\x.exe", WindowsBrowserDiscovery.ExePathOf("\"C:\\a b\\x.exe\" --flag \"%1\""));
        Assert.Equal("C:\\a\\x.exe", WindowsBrowserDiscovery.ExePathOf("C:\\a\\x.exe -url %1"));
        Assert.Null(WindowsBrowserDiscovery.ExePathOf(""));
        Assert.Null(WindowsBrowserDiscovery.ExePathOf(null));
        Assert.Null(WindowsBrowserDiscovery.ExePathOf("\"unterminated"));
    }

    /// <summary>
    /// When an address is opened in a Mac application, then the plan is open -a with the application's path and the address;
    /// on Windows the program with the address; for the default there is no plan, the platform's own launcher opens it.
    /// </summary>
    [Fact(DisplayName = "REQ-FN-556 the launch plan names the program and its arguments per kind")]
    public void LaunchPlanPerKind()
    {
        var vMac = BrowserLaunchPlan.For(new BrowserInfo("com.google.Chrome", "Google Chrome", BrowserKind.MacApp, "/Applications/Google Chrome.app"), "http://localhost:5000");
        Assert.Equal("/usr/bin/open", vMac!.FileName);
        Assert.Equal(["-a", "/Applications/Google Chrome.app", "http://localhost:5000"], vMac.Arguments.ToArray());

        var vWindows = BrowserLaunchPlan.For(new BrowserInfo("Google Chrome", "Google Chrome", BrowserKind.WindowsExe, "C:\\c\\chrome.exe"), "http://localhost:5000");
        Assert.Equal("C:\\c\\chrome.exe", vWindows!.FileName);
        Assert.Equal(["http://localhost:5000"], vWindows.Arguments.ToArray());

        Assert.Null(BrowserLaunchPlan.For(BrowserInfo.SystemDefault(), "http://localhost:5000"));
    }

    private static string WriteApp(string aFolder, string aFileName, string aBundleId, string aName, string? aDisplayName, string[] aSchemes, bool aOpensHtml = false)
    {
        var vBundle = Path.Combine(aFolder, aFileName + ".app");
        Directory.CreateDirectory(Path.Combine(vBundle, "Contents"));
        var vTypes = aSchemes.Length == 0
            ? string.Empty
            : "<key>CFBundleURLTypes</key><array><dict><key>CFBundleURLSchemes</key><array>" + string.Concat(aSchemes.Select(s => $"<string>{s}</string>")) + "</array></dict></array>";
        var vDocs = aOpensHtml ? "<key>CFBundleDocumentTypes</key><array><dict><key>LSItemContentTypes</key><array><string>public.html</string></array></dict></array>" : string.Empty;
        var vDisplay = aDisplayName is null ? string.Empty : $"<key>CFBundleDisplayName</key><string>{aDisplayName}</string>";
        File.WriteAllText(
            Path.Combine(vBundle, "Contents", "Info.plist"),
            $"""<?xml version="1.0" encoding="UTF-8"?><!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd"><plist version="1.0"><dict><key>CFBundleIdentifier</key><string>{aBundleId}</string><key>CFBundleName</key><string>{aName}</string>{vDisplay}{vTypes}{vDocs}</dict></plist>""");
        return vBundle;
    }

    private sealed class FixedBrowsers(IReadOnlyList<BrowserInfo> aInstalled, string? aDefaultId) : IPlatformBrowsers
    {
        public IReadOnlyList<BrowserInfo> Installed() => aInstalled;

        public string? DefaultId() => aDefaultId;
    }

    /// <summary>A registry held in a dictionary: a key's default value and named values, keys found by their path prefix.</summary>
    private sealed class FakeRegistry : IRegistryView
    {
        private readonly Dictionary<(RegistryHive, string), Dictionary<string, string>> objKeys = new();

        public void Add(RegistryHive aHive, string aPath, string? aDefault, (string Name, string Value)? aNamed = null)
        {
            var vValues = objKeys.TryGetValue((aHive, aPath.ToLowerInvariant()), out var vExisting) ? vExisting : objKeys[(aHive, aPath.ToLowerInvariant())] = new();
            if (aDefault is not null)
            {
                vValues[string.Empty] = aDefault;
            }

            if (aNamed is { } vNamed)
            {
                vValues[vNamed.Name] = vNamed.Value;
            }
        }

        public IReadOnlyList<string> SubKeyNames(RegistryHive aHive, string aPath)
        {
            var vPrefix = aPath.ToLowerInvariant() + "\\";
            var vNames = new List<string>();
            foreach (var (vHive, vPath) in objKeys.Keys)
            {
                if (vHive == aHive && vPath.StartsWith(vPrefix, StringComparison.Ordinal) && !vPath[vPrefix.Length..].Contains('\\'))
                {
                    vNames.Add(OriginalName(vPath[vPrefix.Length..]));
                }
            }

            return vNames;
        }

        public string? GetValue(RegistryHive aHive, string aPath, string aName) =>
            objKeys.TryGetValue((aHive, aPath.ToLowerInvariant()), out var vValues) && vValues.TryGetValue(aName, out var vValue) ? vValue : null;

        /// <summary>Key names are kept lower case for lookup; the names the tests assert on are restored here.</summary>
        private static string OriginalName(string aLower) => aLower switch
        {
            "google chrome" => "Google Chrome",
            "microsoft edge" => "Microsoft Edge",
            "firefox.exe" => "FIREFOX.EXE",
            "gone" => "Gone",
            _ => aLower
        };
    }
}
