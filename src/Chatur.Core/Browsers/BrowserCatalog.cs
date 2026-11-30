using System.Diagnostics;
using Microsoft.Extensions.Logging;
using System.Runtime.Versioning;

namespace Chatur.Core.Browsers;

/// <summary>
/// The list beside Run: <c>Default browser</c> first, then the browsers this computer has, found by the discovery for its
/// operating system (REQ-UI-134). The discovery runs a program or two, so the list is kept for a minute.
/// </summary>
public sealed class BrowserCatalog : IBrowserCatalog
{
    private static readonly TimeSpan KeepFor = TimeSpan.FromSeconds(60);

    private readonly IPlatformBrowsers? objPlatform;
    private readonly Lock objLock = new();
    private IReadOnlyList<BrowserInfo>? objList;
    private DateTime objListedAt;

    /// <summary>Creates the catalog over this computer's own discovery.</summary>
    public BrowserCatalog()
        : this(ForThisComputer())
    {
    }

    /// <summary>Creates the catalog over a given discovery (tests); <see langword="null"/> is a computer with none.</summary>
    /// <param name="aPlatform">The discovery for the operating system.</param>
    public BrowserCatalog(IPlatformBrowsers? aPlatform)
    {
        objPlatform = aPlatform;
    }

    /// <inheritdoc />
    public IReadOnlyList<BrowserInfo> List()
    {
        lock (objLock)
        {
            if (objList is null || DateTime.UtcNow - objListedAt > KeepFor)
            {
                objList = Build(objPlatform);
                objListedAt = DateTime.UtcNow;
            }

            return objList;
        }
    }

    /// <summary>The list for a discovery: Default browser, then the installed browsers by name.</summary>
    /// <param name="aPlatform">The discovery, or <see langword="null"/> for none.</param>
    public static IReadOnlyList<BrowserInfo> Build(IPlatformBrowsers? aPlatform)
    {
        IReadOnlyList<BrowserInfo> vInstalled = [];
        string? vDefaultId = null;
        if (aPlatform is not null)
        {
            try
            {
                vInstalled = aPlatform.Installed();
                vDefaultId = aPlatform.DefaultId();
            }
            catch (Exception aException) when (aException is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                // A computer that cannot say offers only its default.
            }
        }

        var vNow = vDefaultId is null ? null : vInstalled.FirstOrDefault(b => Matches(b, vDefaultId));
        var vList = new List<BrowserInfo> { BrowserInfo.SystemDefault(vNow?.Name ?? string.Empty) };
        vList.AddRange(vInstalled.OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase));
        return vList;
    }

    /// <summary>Whether a browser is the one the default's id names: the same id, or a Windows family word its key or name contains.</summary>
    private static bool Matches(BrowserInfo aBrowser, string aDefaultId) =>
        string.Equals(aBrowser.Id, aDefaultId, StringComparison.OrdinalIgnoreCase)
        || (aBrowser.Kind == BrowserKind.WindowsExe
            && (aBrowser.Id.Contains(aDefaultId, StringComparison.OrdinalIgnoreCase) || aBrowser.Name.Contains(aDefaultId, StringComparison.OrdinalIgnoreCase)));

    private static IPlatformBrowsers? ForThisComputer()
    {
        if (OperatingSystem.IsMacOS() || OperatingSystem.IsMacCatalyst())
        {
            return MacBrowserDiscovery.ForThisMac();
        }

        return OperatingSystem.IsWindows() ? WindowsDiscovery() : null;
    }

    [SupportedOSPlatform("windows")]
    private static WindowsBrowserDiscovery WindowsDiscovery() => WindowsBrowserDiscovery.ForThisComputer();
}

/// <summary>What starting one browser takes: a program and its arguments, as plain data (REQ-FN-556).</summary>
/// <param name="FileName">The program to start.</param>
/// <param name="Arguments">Its arguments, one each.</param>
public sealed record BrowserLaunchPlan(string FileName, IReadOnlyList<string> Arguments)
{
    /// <summary>The plan for opening <paramref name="aUrl"/> in <paramref name="aBrowser"/>: <c>open -a &lt;app&gt; &lt;url&gt;</c> on a Mac, the program with the address on Windows.</summary>
    /// <param name="aBrowser">The browser, not the computer's default.</param>
    /// <param name="aUrl">The address.</param>
    /// <returns>The plan, or <see langword="null"/> for the computer's default, which is opened by the platform's own launcher.</returns>
    public static BrowserLaunchPlan? For(BrowserInfo aBrowser, string aUrl) => aBrowser.Kind switch
    {
        BrowserKind.MacApp => new BrowserLaunchPlan("/usr/bin/open", ["-a", aBrowser.Command, aUrl]),
        BrowserKind.WindowsExe => new BrowserLaunchPlan(aBrowser.Command, [aUrl]),
        _ => null
    };
}

/// <summary>
/// Starts the chosen browser for real: the plan's program, or the computer's own launcher for the default (REQ-FN-556).
/// </summary>
public sealed class ProcessBrowserLauncher : IBrowserLauncher
{
    private readonly Platform.IProcessLauncher objLauncher;
    private readonly ILogger<ProcessBrowserLauncher> objLogger;

    /// <summary>Creates the launcher.</summary>
    /// <param name="aLauncher">Opens an address in the computer's default browser.</param>
    /// <param name="aLogger">Where a launch that failed is logged.</param>
    public ProcessBrowserLauncher(Platform.IProcessLauncher aLauncher, ILogger<ProcessBrowserLauncher> aLogger)
    {
        objLauncher = aLauncher;
        objLogger = aLogger;
    }

    /// <inheritdoc />
    public Task OpenAsync(string aUrl, BrowserInfo aBrowser, CancellationToken aCt = default)
    {
        var vPlan = BrowserLaunchPlan.For(aBrowser, aUrl);
        if (vPlan is null)
        {
            return objLauncher.OpenBrowserAsync(aUrl, aCt);
        }

        try
        {
            var vInfo = new ProcessStartInfo(vPlan.FileName) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var vArgument in vPlan.Arguments)
            {
                vInfo.ArgumentList.Add(vArgument);
            }

            using var vProcess = Process.Start(vInfo);
        }
        catch (Exception aException) when (aException is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            objLogger.LogWarning(aException, "Could not open {Url} in {Browser}", aUrl, aBrowser.Name);
        }

        return Task.CompletedTask;
    }
}
