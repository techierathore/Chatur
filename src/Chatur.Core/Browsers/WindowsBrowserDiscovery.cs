using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Chatur.Core.Browsers;

/// <summary>Which half of the registry a read is from (REQ-UI-134).</summary>
public enum RegistryHive
{
    /// <summary><c>HKEY_LOCAL_MACHINE</c>: browsers installed for every user.</summary>
    LocalMachine,

    /// <summary><c>HKEY_CURRENT_USER</c>: browsers installed for this user, and the user's own choices.</summary>
    CurrentUser
}

/// <summary>The small part of the Windows registry browser discovery reads. A seam so its parsing is tested on any machine (REQ-UI-134).</summary>
public interface IRegistryView
{
    /// <summary>The names of the keys directly under <paramref name="aPath"/>; none when it does not exist.</summary>
    /// <param name="aHive">The hive to read.</param>
    /// <param name="aPath">The key's path under the hive.</param>
    IReadOnlyList<string> SubKeyNames(RegistryHive aHive, string aPath);

    /// <summary>A key's value as text; the key's default value when <paramref name="aName"/> is empty; <see langword="null"/> when there is none.</summary>
    /// <param name="aHive">The hive to read.</param>
    /// <param name="aPath">The key's path under the hive.</param>
    /// <param name="aName">The value's name, or empty for the default value.</param>
    string? GetValue(RegistryHive aHive, string aPath, string aName);
}

/// <summary>The real registry. Windows only; nothing else constructs it.</summary>
[SupportedOSPlatform("windows")]
public sealed class SystemRegistryView : IRegistryView
{
    /// <inheritdoc />
    public IReadOnlyList<string> SubKeyNames(RegistryHive aHive, string aPath)
    {
        try
        {
            using var vKey = Root(aHive).OpenSubKey(aPath);
            return vKey?.GetSubKeyNames() ?? [];
        }
        catch (Exception aException) when (aException is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return [];
        }
    }

    /// <inheritdoc />
    public string? GetValue(RegistryHive aHive, string aPath, string aName)
    {
        try
        {
            using var vKey = Root(aHive).OpenSubKey(aPath);
            return vKey?.GetValue(aName) as string;
        }
        catch (Exception aException) when (aException is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    private static Microsoft.Win32.RegistryKey Root(RegistryHive aHive) =>
        aHive == RegistryHive.LocalMachine ? Registry.LocalMachine : Registry.CurrentUser;
}

/// <summary>
/// Windows' browsers: each key under <c>SOFTWARE\Clients\StartMenuInternet</c> (machine-wide, 32-bit view and this user's) with its
/// name and its <c>shell\open\command</c>, and the computer's default from the <c>http</c> <c>UserChoice</c> ProgId (REQ-UI-134).
/// </summary>
public sealed class WindowsBrowserDiscovery : IPlatformBrowsers
{
    private const string UserChoice = @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice";

    private static readonly (RegistryHive Hive, string Path)[] ClientRoots =
    [
        (RegistryHive.CurrentUser, @"SOFTWARE\Clients\StartMenuInternet"),
        (RegistryHive.LocalMachine, @"SOFTWARE\Clients\StartMenuInternet"),
        (RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Clients\StartMenuInternet")
    ];

    private readonly IRegistryView objRegistry;
    private readonly Func<string, bool> objFileExists;

    /// <summary>Creates the discovery.</summary>
    /// <param name="aRegistry">The registry to read.</param>
    /// <param name="aFileExists">Whether a program is really on disk; a browser whose program is gone is not offered.</param>
    public WindowsBrowserDiscovery(IRegistryView aRegistry, Func<string, bool> aFileExists)
    {
        objRegistry = aRegistry;
        objFileExists = aFileExists;
    }

    /// <summary>The discovery over this computer's registry. Windows only.</summary>
    [SupportedOSPlatform("windows")]
    public static WindowsBrowserDiscovery ForThisComputer() => new(new SystemRegistryView(), File.Exists);

    /// <inheritdoc />
    public IReadOnlyList<BrowserInfo> Installed()
    {
        var vResult = new List<BrowserInfo>();
        foreach (var (vHive, vRoot) in ClientRoots)
        {
            foreach (var vKeyName in objRegistry.SubKeyNames(vHive, vRoot))
            {
                var vKey = $@"{vRoot}\{vKeyName}";
                var vName = objRegistry.GetValue(vHive, vKey, string.Empty);
                var vExe = ExePathOf(objRegistry.GetValue(vHive, $@"{vKey}\shell\open\command", string.Empty));
                if (vExe is null || !objFileExists(vExe))
                {
                    continue;
                }

                vResult.Add(new BrowserInfo(vKeyName, string.IsNullOrWhiteSpace(vName) ? vKeyName : vName.Trim(), BrowserKind.WindowsExe, vExe));
            }
        }

        // One browser once, however many places register it (this user's, then the machine's).
        return vResult.DistinctBy(b => b.Command, StringComparer.OrdinalIgnoreCase).DistinctBy(b => b.Id, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <inheritdoc />
    public string? DefaultId()
    {
        var vProgId = objRegistry.GetValue(RegistryHive.CurrentUser, UserChoice, "ProgId");
        if (string.IsNullOrWhiteSpace(vProgId))
        {
            return null;
        }

        // A browser names the ProgId it handles http with under its own Capabilities.
        foreach (var (vHive, vRoot) in ClientRoots)
        {
            foreach (var vKeyName in objRegistry.SubKeyNames(vHive, vRoot))
            {
                var vHandles = objRegistry.GetValue(vHive, $@"{vRoot}\{vKeyName}\Capabilities\URLAssociations", "http");
                if (string.Equals(vHandles, vProgId, StringComparison.OrdinalIgnoreCase))
                {
                    return vKeyName;
                }
            }
        }

        // Failing that, the ProgId's own name: ChromeHTML, MSEdgeHTM, FirefoxURL-..., BraveHTML, OperaStable...
        return ProgIdFamily(vProgId);
    }

    /// <summary>The browser a ProgId belongs to by its name, as the Start menu key's name (a match is made by <see cref="BrowserCatalog"/>).</summary>
    /// <param name="aProgId">The <c>ProgId</c> under <c>UserChoice</c>.</param>
    /// <returns>A word that the browser's key or name contains, or <see langword="null"/> when it is not a known family.</returns>
    public static string? ProgIdFamily(string aProgId)
    {
        var vId = aProgId.ToLowerInvariant();
        foreach (var (vPrefix, vFamily) in new[] { ("chromehtml", "Google Chrome"), ("msedgehtm", "Microsoft Edge"), ("firefoxurl", "Firefox"), ("bravehtml", "Brave"), ("operastable", "Opera"), ("vivaldihtm", "Vivaldi"), ("ie.http", "IEXPLORE") })
        {
            if (vId.StartsWith(vPrefix, StringComparison.Ordinal))
            {
                return vFamily;
            }
        }

        return null;
    }

    /// <summary>
    /// The program in a <c>shell\open\command</c> value, without its arguments: <c>"C:\...\chrome.exe" --flag</c> and an unquoted
    /// <c>C:\...\firefox.exe -osint</c> both give the path of the exe.
    /// </summary>
    /// <param name="aCommand">The command line as the registry holds it.</param>
    /// <returns>The program's path, or <see langword="null"/> when the value names none.</returns>
    public static string? ExePathOf(string? aCommand)
    {
        var vCommand = aCommand?.Trim();
        if (string.IsNullOrEmpty(vCommand))
        {
            return null;
        }

        if (vCommand[0] == '"')
        {
            var vEnd = vCommand.IndexOf('"', 1);
            return vEnd > 1 ? vCommand[1..vEnd] : null;
        }

        var vExe = vCommand.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return vExe > 0 ? vCommand[..(vExe + 4)] : null;
    }
}
