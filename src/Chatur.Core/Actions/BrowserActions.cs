using Chatur.Core.Browsers;
using Chatur.Core.Data;
using Dapper;

namespace Chatur.Core.Actions;

/// <summary>
/// <see cref="IBrowserActions"/> over the browsers <see cref="IBrowserCatalog"/> finds. The choice is kept for each project in the
/// account's own <c>Setting</c> table under <c>Run.Browser.{ProjectId}</c>, as the several-startup-projects choice is under
/// <c>Startup.Projects.{ProjectId}</c>, so no migration is needed (REQ-UI-136).
/// </summary>
public sealed class BrowserActions : IBrowserActions
{
    private readonly IDbConnectionFactory objDb;
    private readonly IBrowserCatalog objCatalog;
    private readonly IBrowserLauncher objLauncher;

    /// <summary>Creates the action set.</summary>
    /// <param name="aDb">Opens connections to Chatur's own database.</param>
    /// <param name="aCatalog">Lists the browsers installed here.</param>
    /// <param name="aLauncher">Starts a browser.</param>
    public BrowserActions(IDbConnectionFactory aDb, IBrowserCatalog aCatalog, IBrowserLauncher aLauncher)
    {
        objDb = aDb;
        objCatalog = aCatalog;
        objLauncher = aLauncher;
    }

    /// <summary>The key a project's browser is kept under.</summary>
    /// <param name="aProjectId">The project.</param>
    public static string SettingKey(int aProjectId) => $"Run.Browser.{aProjectId}";

    /// <inheritdoc />
    public async Task<BrowserChoice> ListAsync(int aProjectId, CancellationToken aCt = default)
    {
        var vBrowsers = await Task.Run(objCatalog.List, aCt).ConfigureAwait(false);
        var vChosen = await ChosenAsync(aProjectId, vBrowsers).ConfigureAwait(false);
        return new BrowserChoice(vBrowsers, vChosen.Id);
    }

    /// <inheritdoc />
    public async Task<bool> SetAsync(int aProjectId, string aBrowserId, CancellationToken aCt = default)
    {
        var vBrowsers = await Task.Run(objCatalog.List, aCt).ConfigureAwait(false);
        var vBrowser = vBrowsers.FirstOrDefault(b => string.Equals(b.Id, aBrowserId, StringComparison.OrdinalIgnoreCase));
        if (vBrowser is null)
        {
            return false;
        }

        using var vConnection = objDb.OpenConnection();
        var vKey = SettingKey(aProjectId);
        await vConnection.ExecuteAsync(
            "INSERT INTO Setting (Key, Value) VALUES (@vKey, @vValue) ON CONFLICT (Key) DO UPDATE SET Value = excluded.Value",
            new { vKey, vValue = vBrowser.Id }).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    public async Task<BrowserInfo> OpenAsync(int aProjectId, string aUrl, CancellationToken aCt = default)
    {
        var vBrowsers = await Task.Run(objCatalog.List, aCt).ConfigureAwait(false);
        var vBrowser = await ChosenAsync(aProjectId, vBrowsers).ConfigureAwait(false);
        await objLauncher.OpenAsync(aUrl, vBrowser, aCt).ConfigureAwait(false);
        return vBrowser;
    }

    /// <summary>The project's chosen browser; the computer's default when none is kept or the kept one is no longer installed.</summary>
    private async Task<BrowserInfo> ChosenAsync(int aProjectId, IReadOnlyList<BrowserInfo> aBrowsers)
    {
        using var vConnection = objDb.OpenConnection();
        var vKey = SettingKey(aProjectId);
        var vId = await vConnection.QuerySingleOrDefaultAsync<string>("SELECT Value FROM Setting WHERE Key = @vKey", new { vKey }).ConfigureAwait(false);
        return aBrowsers.FirstOrDefault(b => string.Equals(b.Id, vId, StringComparison.OrdinalIgnoreCase)) ?? aBrowsers[0];
    }
}
