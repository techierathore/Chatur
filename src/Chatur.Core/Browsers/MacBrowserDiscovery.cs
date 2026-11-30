using System.Diagnostics;
using System.Text.Json;

namespace Chatur.Core.Browsers;

/// <summary>Reads one application's <c>Info.plist</c> (REQ-UI-134). A seam so the discovery is tested without real applications.</summary>
public interface IInfoPlistReader
{
    /// <summary>Reads the property list at <paramref name="aPath"/>.</summary>
    /// <param name="aPath">The path of an <c>Info.plist</c> file.</param>
    /// <returns>The reading, or <see langword="null"/> when it cannot be read.</returns>
    InfoPlist? Read(string aPath);
}

/// <summary>
/// The real reader: an XML property list is parsed in place; a binary one is converted to JSON by the system's
/// own <c>/usr/bin/plutil</c>, which every Mac has.
/// </summary>
public sealed class InfoPlistReader : IInfoPlistReader
{
    private const string Plutil = "/usr/bin/plutil";

    /// <inheritdoc />
    public InfoPlist? Read(string aPath)
    {
        try
        {
            var vBytes = File.ReadAllBytes(aPath);
            if (vBytes.Length > 5 && vBytes[0] == (byte)'b' && vBytes[1] == (byte)'p' && vBytes[2] == (byte)'l')
            {
                var vJson = ToJson(aPath);
                return vJson is null ? null : InfoPlist.FromJson(vJson);
            }

            return InfoPlist.FromXml(System.Text.Encoding.UTF8.GetString(vBytes));
        }
        catch (Exception aException) when (aException is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Runs <c>plutil -convert json</c> on a property list and returns its JSON, or <see langword="null"/> when that fails.</summary>
    /// <param name="aPath">The property list's path.</param>
    internal static string? ToJson(string aPath)
    {
        if (!File.Exists(Plutil))
        {
            return null;
        }

        try
        {
            var vInfo = new ProcessStartInfo(Plutil) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var vArgument in new[] { "-convert", "json", "-o", "-", "--", aPath })
            {
                vInfo.ArgumentList.Add(vArgument);
            }

            using var vProcess = Process.Start(vInfo);
            if (vProcess is null)
            {
                return null;
            }

            var vOutput = vProcess.StandardOutput.ReadToEnd();
            vProcess.StandardError.ReadToEnd();
            return vProcess.WaitForExit(10_000) && vProcess.ExitCode == 0 ? vOutput : null;
        }
        catch (Exception aException) when (aException is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }
}

/// <summary>
/// The Mac's browsers: every application in the application folders whose <c>Info.plist</c> says it opens
/// <c>http</c> or <c>https</c> addresses (Safari, Google Chrome, Firefox, Microsoft Edge, Arc, Brave, Opera, Vivaldi,
/// Chromium and any other), and the one LaunchServices has as the handler of <c>http</c> (REQ-UI-134).
/// </summary>
public sealed class MacBrowserDiscovery : IPlatformBrowsers
{
    private readonly IReadOnlyList<string> objApplicationFolders;
    private readonly IInfoPlistReader objReader;
    private readonly string? objLaunchServicesFile;

    /// <summary>Creates the discovery.</summary>
    /// <param name="aApplicationFolders">The folders that hold <c>.app</c> bundles: <c>/Applications</c> and <c>~/Applications</c> on a real Mac.</param>
    /// <param name="aReader">Reads each application's property list.</param>
    /// <param name="aLaunchServicesFile">The LaunchServices preferences file that names the default handlers, or <see langword="null"/> to not look.</param>
    public MacBrowserDiscovery(IReadOnlyList<string> aApplicationFolders, IInfoPlistReader aReader, string? aLaunchServicesFile)
    {
        objApplicationFolders = aApplicationFolders;
        objReader = aReader;
        objLaunchServicesFile = aLaunchServicesFile;
    }

    /// <summary>The discovery over this Mac's own folders.</summary>
    public static MacBrowserDiscovery ForThisMac()
    {
        var vHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new MacBrowserDiscovery(
            ["/Applications", Path.Combine(vHome, "Applications")],
            new InfoPlistReader(),
            Path.Combine(vHome, "Library", "Preferences", "com.apple.LaunchServices", "com.apple.launchservices.secure.plist"));
    }

    /// <inheritdoc />
    public IReadOnlyList<BrowserInfo> Installed()
    {
        var vBundles = new List<string>();
        foreach (var vFolder in objApplicationFolders)
        {
            try
            {
                if (Directory.Exists(vFolder))
                {
                    vBundles.AddRange(Directory.EnumerateDirectories(vFolder, "*.app"));
                }
            }
            catch (Exception aException) when (aException is IOException or UnauthorizedAccessException)
            {
                // A folder that cannot be listed offers no browsers.
            }
        }

        var vFound = new BrowserInfo?[vBundles.Count];
        Parallel.For(0, vBundles.Count, vIndex =>
        {
            var vBundle = vBundles[vIndex];
            var vPlist = objReader.Read(Path.Combine(vBundle, "Contents", "Info.plist"));
            if (vPlist is { OpensWebAddresses: true })
            {
                var vName = vPlist.Name.Length > 0 ? vPlist.Name : Path.GetFileNameWithoutExtension(vBundle);
                vFound[vIndex] = new BrowserInfo(vPlist.BundleId, vName, BrowserKind.MacApp, vBundle);
            }
        });

        // One browser once, however many copies are installed (the first folder wins).
        return vFound.OfType<BrowserInfo>().DistinctBy(b => b.Id, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <inheritdoc />
    public string? DefaultId()
    {
        // A Mac that has never been told otherwise opens web addresses in Safari.
        const string SafariId = "com.apple.Safari";
        if (objLaunchServicesFile is null || !File.Exists(objLaunchServicesFile))
        {
            return SafariId;
        }

        var vJson = InfoPlistReader.ToJson(objLaunchServicesFile);
        return (vJson is null ? null : DefaultBundleIdFromLaunchServices(vJson)) ?? SafariId;
    }

    /// <summary>The bundle identifier LaunchServices has as the handler of <c>http</c>, from its preferences as JSON.</summary>
    /// <param name="aJson">The preferences file converted to JSON.</param>
    /// <returns>The bundle identifier, or <see langword="null"/> when none is named.</returns>
    public static string? DefaultBundleIdFromLaunchServices(string aJson)
    {
        try
        {
            using var vDocument = JsonDocument.Parse(aJson);
            if (!vDocument.RootElement.TryGetProperty("LSHandlers", out var vHandlers) || vHandlers.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            foreach (var vHandler in vHandlers.EnumerateArray())
            {
                if (vHandler.ValueKind == JsonValueKind.Object
                    && vHandler.TryGetProperty("LSHandlerURLScheme", out var vScheme)
                    && string.Equals(vScheme.GetString(), "http", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var vRole in new[] { "LSHandlerRoleAll", "LSHandlerRoleViewer" })
                    {
                        if (vHandler.TryGetProperty(vRole, out var vId) && vId.ValueKind == JsonValueKind.String && vId.GetString() is { Length: > 0 } vValue)
                        {
                            return vValue;
                        }
                    }
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
