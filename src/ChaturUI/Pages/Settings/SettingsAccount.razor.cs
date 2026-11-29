namespace ChaturUI.Pages.Settings;

/// <summary>
/// Settings ▸ Account. Shows the signed-in account from <see cref="Chatur.Core.AppState.CurrentUser"/> and this
/// installation's device id from <see cref="Chatur.Core.Actions.IAccountActions.DeviceIdAsync"/> (REQ-FN-002), and
/// follows a sign-in or sign-out while it is open.
/// </summary>
public partial class SettingsAccount : IDisposable
{
    private string? objDeviceId;

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        State.Changed += OnStateChanged;
        objDeviceId = await Accounts.DeviceIdAsync();
    }

    private void OnStateChanged() => _ = InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    public void Dispose() => State.Changed -= OnStateChanged;
}
