using Microsoft.JSInterop;

namespace ChaturUI.Services;

/// <summary>
/// The main window's keyboard shortcuts, via <c>wwwroot/js/shortcuts.js</c>, each Ctrl+key on Windows and ⌘+key on a
/// Mac (REQ-UI-073): Ctrl+, opens Settings, Ctrl+B builds, Ctrl+R runs and Ctrl+Shift+R stops — the shortcuts
/// Tools ▸ Settings and Project ▸ Build, Run and Stop show.
/// </summary>
public sealed class ShortcutInterop : IAsyncDisposable
{
    /// <summary>The page's script runtime, so a clean-up for a page that has gone is skipped (REQ-NFR-011).</summary>
    private readonly IJSRuntime objJs;

    private const string ModulePath = "./_content/ChaturUI/js/shortcuts.js";

    private readonly Lazy<Task<IJSObjectReference>> objModuleTask;

    /// <summary>Creates the interop wrapper.</summary>
    /// <param name="aJs">The JS runtime to import <c>shortcuts.js</c> from.</param>
    public ShortcutInterop(IJSRuntime aJs)
    {
        objJs = aJs;
        objModuleTask = new Lazy<Task<IJSObjectReference>>(
            () => aJs.InvokeAsync<IJSObjectReference>("import", ModulePath).AsTask());
    }

    /// <summary>
    /// Starts listening; each shortcut calls the matching <c>[JSInvokable]</c> method on
    /// <paramref name="aTarget"/> (<c>OnSettingsShortcut</c>, <c>OnBuildShortcut</c>,
    /// <c>OnRunShortcut</c>, <c>OnStopShortcut</c>).
    /// </summary>
    /// <param name="aTarget">The component the shortcuts call back.</param>
    /// <returns>The listener; dispose it to stop listening.</returns>
    public async Task<IJSObjectReference> ListenAsync<T>(DotNetObjectReference<T> aTarget) where T : class
    {
        var vModule = await objModuleTask.Value.ConfigureAwait(false);
        return await vModule.InvokeAsync<IJSObjectReference>("listen", aTarget).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (objModuleTask.IsValueCreated)
        {
            // Never waits on a page that has gone (JsCleanUp, REQ-FN-009).
            await JsCleanUp.RunAsync(objJs, async () =>
            {
                var vModule = await objModuleTask.Value.ConfigureAwait(false);
                await vModule.DisposeAsync().ConfigureAwait(false);
            }).ConfigureAwait(false);
        }
    }
}
