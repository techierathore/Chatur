using Chatur.Core;
using Chatur.Core.Actions;
using Chatur.Core.Browsers;
using Microsoft.AspNetCore.Components;

namespace ChaturUI.Shell;

/// <summary>
/// Code-behind for <c>RunBrowserPicker.razor</c> (REQ-UI-134, REQ-UI-135, REQ-UI-136): the list of browsers beside Run. It is
/// shown only while the project to run is a web project, and a pick is kept for the open project through
/// <see cref="IBrowserActions.SetAsync"/>.
/// </summary>
public partial class RunBrowserPicker : IDisposable
{
    private BrowserChoice objChoice = new([BrowserInfo.SystemDefault()], BrowserInfo.DefaultId);
    private int? objLoadedFor;
    private bool objBrowseOpen;

    [Inject]
    private IBrowserActions Browsers { get; set; } = default!;

    [Inject]
    private AppState AppStateService { get; set; } = default!;

    [Inject]
    private WorkbenchState Workbench { get; set; } = default!;

    private int? ProjectId => AppStateService.SelectedProject?.ProjectId;

    /// <summary>Whether the project to run, or any project that starts with it, is a web project (BRD-299).</summary>
    private bool IsShown => ProjectId is not null
        && (Workbench.HasMultipleStartup ? Workbench.StartupTargets.Any(t => t.IsWeb) : Workbench.SelectedRunTarget?.IsWeb == true);

    private string ChosenName => objChoice.Browsers.FirstOrDefault(b => b.Id == objChoice.ChosenId)?.Name ?? "Default browser";

    private bool IsChosen(BrowserInfo aBrowser) => string.Equals(aBrowser.Id, objChoice.ChosenId, StringComparison.OrdinalIgnoreCase);

    /// <summary>A test id for an id such as <c>com.google.Chrome</c>: lower case, every other character a dash.</summary>
    internal static string Slug(string aId) => new(aId.Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-').ToArray());

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        AppStateService.Changed += OnChanged;
        Workbench.Changed += OnChanged;
        await EnsureLoadedAsync();
    }

    /// <summary>Reads the browsers and the project's choice once for each project, and only once a web project is to run.</summary>
    private async Task EnsureLoadedAsync()
    {
        if (!IsShown || ProjectId is not { } vProjectId || objLoadedFor == vProjectId)
        {
            return;
        }

        objLoadedFor = vProjectId;
        objChoice = await Browsers.ListAsync(vProjectId);
    }

    private async Task ReloadAsync()
    {
        if (ProjectId is { } vProjectId)
        {
            objChoice = await Browsers.ListAsync(vProjectId);
        }
    }

    private async Task ChooseAsync(BrowserInfo aBrowser)
    {
        if (ProjectId is not { } vProjectId)
        {
            return;
        }

        if (await Browsers.SetAsync(vProjectId, aBrowser.Id))
        {
            await ReloadAsync();
        }
    }

    private void OpenBrowseWith() => objBrowseOpen = true;

    private void OnChanged() => _ = InvokeAsync(async () =>
    {
        await EnsureLoadedAsync();
        StateHasChanged();
    });

    /// <inheritdoc />
    public void Dispose()
    {
        AppStateService.Changed -= OnChanged;
        Workbench.Changed -= OnChanged;
    }
}
