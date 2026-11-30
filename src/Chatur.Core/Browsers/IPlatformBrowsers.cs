namespace Chatur.Core.Browsers;

/// <summary>
/// Finds the browsers installed on one kind of computer. One implementation per operating system, chosen once by
/// <see cref="BrowserCatalog"/> behind an <c>OperatingSystem</c> check (REQ-UI-134).
/// </summary>
public interface IPlatformBrowsers
{
    /// <summary>The browsers installed here, not including the computer's default entry.</summary>
    IReadOnlyList<BrowserInfo> Installed();

    /// <summary>The <see cref="BrowserInfo.Id"/> of the browser the computer opens web addresses with, or <see langword="null"/> when it cannot be told.</summary>
    string? DefaultId();
}

/// <summary>The browsers of this computer, the computer's own default first (REQ-UI-134).</summary>
public interface IBrowserCatalog
{
    /// <summary>The list shown beside Run: <c>Default browser</c> first, then each installed browser by name.</summary>
    IReadOnlyList<BrowserInfo> List();
}

/// <summary>Opens an address in one browser (REQ-FN-556). The web harness replaces this with a recorder so a test never starts a real browser.</summary>
public interface IBrowserLauncher
{
    /// <summary>Opens <paramref name="aUrl"/> in <paramref name="aBrowser"/>.</summary>
    /// <param name="aUrl">The address to open.</param>
    /// <param name="aBrowser">The browser; the computer's default when its kind says so.</param>
    /// <param name="aCt">A token that cancels the launch.</param>
    Task OpenAsync(string aUrl, BrowserInfo aBrowser, CancellationToken aCt = default);
}
