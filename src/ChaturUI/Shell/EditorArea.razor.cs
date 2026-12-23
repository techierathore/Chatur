using Chatur.Core;
using Chatur.Core.Actions;
using Chatur.Core.Files;
using ChaturUI.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using TrBlazeUI.Components.CodeEditor;
using TrBlazeUI.Components.Toast;

namespace ChaturUI.Shell;

/// <summary>
/// The Workbench's open-file tabs and editor: opening a file shows its text in a new tab named after
/// it (REQ-UI-040), and a tab with unsaved changes is marked and asks before it is closed
/// (REQ-UI-041).
/// </summary>
/// <remarks>Owning cluster: H (REQ-UI-040, REQ-UI-041); G (REQ-FN-044).</remarks>
public partial class EditorArea : IAsyncDisposable
{
    private string? objPendingCloseId;
    private bool objPendingCloseView;
    private DotNetObjectReference<EditorArea>? objSelfRef;
    private IJSObjectReference? objSaveKeys;

    [Inject]
    private WorkbenchState Workbench { get; set; } = default!;

    [Inject]
    private AppState AppStateService { get; set; } = default!;

    [Inject]
    private IFileActions Files { get; set; } = default!;

    [Inject]
    private EditorInterop Editor { get; set; } = default!;

    [Inject]
    private ToastService Toast { get; set; } = default!;

    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        Workbench.Changed += OnWorkbenchChanged;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool aFirstRender)
    {
        if (!aFirstRender)
        {
            return;
        }

        objSelfRef = DotNetObjectReference.Create(this);
        try
        {
            objSaveKeys = await Editor.ListenForSaveAsync(objSelfRef);
        }
        catch (Exception aException) when (aException is JSException or JSDisconnectedException or TaskCanceledException or InvalidOperationException)
        {
            // The page has gone, or cannot run script yet: the Save button and File ▸ Save still save.
        }
    }

    /// <summary>Ctrl+S, or ⌘S, saves the open file as the Save button does (REQ-FN-044).</summary>
    [JSInvokable]
    public async Task OnSaveShortcut()
    {
        if (Workbench.ActiveFile is { IsDirty: true } vFile && !Workbench.HasPendingChange(vFile.RelativePath))
        {
            await InvokeAsync(SaveActiveAsync);
        }
    }

    private IReadOnlyList<EditorTabItem> TabItems =>
        Workbench.OpenFiles.Select(f => new EditorTabItem(f.Id, f.Name, f.IsDirty))
            .Concat(Workbench.ToolTabs.Select(t => new EditorTabItem(t.Id, t.Title)))
            .ToList();

    /// <summary>
    /// Gives each tab the id the mockups draw: <c>tab-processes</c>, <c>tab-board</c>, <c>tab-process-run</c>,
    /// <c>tab-agent-workspace</c>, and for a file <c>tab-</c> plus its name without the extension, in lower case
    /// (<c>Query.cs</c> is <c>tab-query</c>).
    /// </summary>
    private IReadOnlyDictionary<string, object>? TabAttributesOf(EditorTabItem aItem)
    {
        var vTool = Workbench.ToolTabs.FirstOrDefault(t => t.Id == aItem.Id);
        var vSuffix = vTool is null
            ? System.IO.Path.GetFileNameWithoutExtension(aItem.Label).ToLowerInvariant()
            : vTool.Kind switch
            {
                ToolKind.Processes => "processes",
                ToolKind.Board => "board",
                ToolKind.ProcessRun => "process-run",
                ToolKind.AutoRun => "auto-run",
                ToolKind.RunQueue => "run-queue",
                ToolKind.RunReport => "run-report",
                _ => "agent-workspace"
            };
        return new Dictionary<string, object> { ["data-testid"] = $"tab-{vSuffix}" };
    }

    private void OnActiveIdChanged(string? aId)
    {
        if (aId is not null)
        {
            Workbench.Activate(aId);
        }
    }

    private void OnContentChanged(string aId, string? aValue)
    {
        if (Workbench.OpenFiles.FirstOrDefault(f => f.Id == aId) is { } vFile)
        {
            // The editor hands back bare line feeds; the file keeps its own line endings (REQ-FN-044).
            Workbench.UpdateContent(aId, LineEndings.Keep(vFile.OriginalContent, aValue ?? string.Empty));
        }
    }

    /// <summary>
    /// Saves the active tab's current text to disk (REQ-FN-044), then clears its unsaved mark.
    /// </summary>
    private async Task SaveActiveAsync()
    {
        if (Workbench.ActiveFile is not { } vFile || AppStateService.SelectedProject is not { } vProject)
        {
            return;
        }

        try
        {
            await Files.SaveAsync(vProject.ProjectId, vFile.RelativePath, vFile.CurrentContent);
        }
        catch (Exception aException) when (aException is IOException or UnauthorizedAccessException)
        {
            // The tab stays marked unsaved, so nothing typed is lost.
            Toast.Error(aException.Message, "Could not save the file");
            return;
        }

        Workbench.MarkSaved(vFile.Id);
    }

    /// <summary>
    /// A tab's close button was pressed (REQ-UI-041): a clean tab closes at once, an unsaved one
    /// waits for the confirm dialog.
    /// </summary>
    private void RequestClose(EditorTabItem aItem)
    {
        var vFile = Workbench.OpenFiles.FirstOrDefault(f => f.Id == aItem.Id);
        if (vFile is null)
        {
            // A screen's tab has nothing unsaved; a run carries on without its tab.
            Workbench.Close(aItem.Id);
            return;
        }

        if (vFile.IsDirty)
        {
            // EditorTabs' own close button lives inside a child component; setting this field alone
            // is not guaranteed to repaint EditorArea, so the dialog is asked for explicitly rather
            // than relying on an automatic re-render that a plain field write does not raise.
            objPendingCloseId = vFile.Id;
            StateHasChanged();
        }
        else
        {
            Workbench.Close(vFile.Id);
        }
    }

    /// <summary>
    /// The file view's own close button (REQ-UI-041, owner's test of 25 Nov 2026): a view with no unsaved file closes at
    /// once; with one, it asks the question a single tab asks, and stays open when the person keeps editing.
    /// </summary>
    private void RequestCloseFileView()
    {
        if (Workbench.OpenFiles.Any(f => f.IsDirty))
        {
            objPendingCloseView = true;
            StateHasChanged();
            return;
        }

        Workbench.CloseFileView();
    }

    private void ConfirmDiscardAndClose()
    {
        if (objPendingCloseView)
        {
            foreach (var vDirty in Workbench.OpenFiles.Where(f => f.IsDirty).Select(f => f.Id).ToList())
            {
                Workbench.Close(vDirty);
            }

            Workbench.CloseFileView();
        }
        else if (objPendingCloseId is { } vId)
        {
            Workbench.Close(vId);
        }

        objPendingCloseId = null;
        objPendingCloseView = false;
        StateHasChanged();
    }

    private void CancelClose()
    {
        objPendingCloseId = null;
        objPendingCloseView = false;
        StateHasChanged();
    }

    /// <summary>
    /// Binding <c>OpenChanged</c> as well as <c>Open</c> is what makes AlertDialog treat this as fully
    /// controlled rather than falling back to its own uncontrolled state after the first render — an
    /// <c>Open</c> with no matching <c>OpenChanged</c> was never actually reopening the dialog. Also
    /// catches Escape and an outside click, both of which close the dialog without going through
    /// <see cref="CancelClose"/> otherwise.
    /// </summary>
    private void OnCloseDialogOpenChanged(bool aOpen)
    {
        if (!aOpen)
        {
            CancelClose();
        }
    }

    private void OnWorkbenchChanged() => InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Workbench.Changed -= OnWorkbenchChanged;
        if (objSaveKeys is { } vKeys)
        {
            objSaveKeys = null;
            await JsCleanUp.RunAsync(Js, async () =>
            {
                await vKeys.InvokeVoidAsync("dispose");
                await vKeys.DisposeAsync();
            });
        }

        objSelfRef?.Dispose();
    }
}
