using Chatur.Core.Browsers;

namespace Chatur.Core.Actions;

/// <summary>The browsers a project's web program can be opened in, and the one chosen for it (REQ-UI-134).</summary>
/// <param name="Browsers">Default browser first, then each browser installed on this computer.</param>
/// <param name="ChosenId">The <see cref="BrowserInfo.Id"/> chosen for the project; <c>default</c> when none was chosen or the chosen one is no longer installed.</param>
public sealed record BrowserChoice(IReadOnlyList<BrowserInfo> Browsers, string ChosenId);

/// <summary>
/// The browser a web project opens in: the list of what this computer has, the choice kept for each project, and the opening
/// itself (REQ-UI-134, REQ-UI-135, REQ-FN-556, REQ-UI-136).
/// </summary>
public interface IBrowserActions
{
    /// <summary>The installed browsers and the one chosen for the project.</summary>
    /// <param name="aProjectId">The project.</param>
    /// <param name="aCt">A token that cancels the call.</param>
    Task<BrowserChoice> ListAsync(int aProjectId, CancellationToken aCt = default);

    /// <summary>Keeps <paramref name="aBrowserId"/> as the project's browser. An id this computer does not have is refused.</summary>
    /// <param name="aProjectId">The project.</param>
    /// <param name="aBrowserId">The <see cref="BrowserInfo.Id"/> to keep.</param>
    /// <param name="aCt">A token that cancels the call.</param>
    /// <returns><see langword="true"/> when it was kept.</returns>
    Task<bool> SetAsync(int aProjectId, string aBrowserId, CancellationToken aCt = default);

    /// <summary>Opens <paramref name="aUrl"/> in the project's chosen browser, or the computer's default when none is chosen.</summary>
    /// <param name="aProjectId">The project.</param>
    /// <param name="aUrl">The address to open.</param>
    /// <param name="aCt">A token that cancels the call.</param>
    /// <returns>The browser it was opened in.</returns>
    Task<BrowserInfo> OpenAsync(int aProjectId, string aUrl, CancellationToken aCt = default);
}
