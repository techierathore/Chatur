using Chatur.Core.Actions;
using Chatur.Core.Browsers;
using Microsoft.AspNetCore.Components;

namespace ChaturUI.Shell;

/// <summary>
/// Code-behind for <c>BrowseWithDialog.razor</c> (REQ-UI-135): lists the browsers this computer has, with the project's
/// current one picked, and keeps the pick for the project through <see cref="IBrowserActions.SetAsync"/>.
/// </summary>
public partial class BrowseWithDialog
{
    private IReadOnlyList<BrowserInfo> objBrowsers = [];
    private string objPicked = BrowserInfo.DefaultId;
    private bool objIsBusy;
    private bool objWasOpen;

    [Inject]
    private IBrowserActions Browsers { get; set; } = default!;

    /// <summary>Whether the dialog is open. Two-way bindable from the caller with <c>@bind-Open</c>.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when <see cref="Open"/> changes, including when the dialog closes itself.</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>The project the choice is kept for.</summary>
    [Parameter]
    public int? ProjectId { get; set; }

    /// <summary>Raised once the pick is kept, so the list beside Run shows it.</summary>
    [Parameter]
    public EventCallback Saved { get; set; }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        var vJustOpened = Open && !objWasOpen;
        objWasOpen = Open;
        if (!vJustOpened || ProjectId is not { } vProjectId)
        {
            return;
        }

        var vChoice = await Browsers.ListAsync(vProjectId);
        objBrowsers = vChoice.Browsers;
        objPicked = vChoice.ChosenId;
    }

    private async Task SetDefaultAsync()
    {
        if (ProjectId is not { } vProjectId)
        {
            return;
        }

        objIsBusy = true;
        try
        {
            if (await Browsers.SetAsync(vProjectId, objPicked))
            {
                await Saved.InvokeAsync();
                await OpenChanged.InvokeAsync(false);
            }
        }
        finally
        {
            objIsBusy = false;
        }
    }
}
