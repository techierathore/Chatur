using Chatur.Core.Data;
using Chatur.Core.Platform;
using Dapper;

namespace Chatur.Core.Accounts;

/// <summary>
/// This installation's own device id: generated once, kept in the <c>Installation</c> table and the
/// same for the life of the installation (REQ-FN-002). Device sign-in sends it in its body, and every
/// App Manager call sends it as <c>X-Device-Id</c>, which an installed-app key requires
/// (AppManager API usage guide §2.1.1).
/// </summary>
public static class InstallationId
{
    /// <summary>Reads the installation's device id, creating and storing it on first use.</summary>
    /// <param name="aDb">Opens connections to Chatur's database.</param>
    /// <param name="aClock">Stamps the row when the id is first created.</param>
    /// <param name="aCt">Cancels the read or write.</param>
    public static async Task<string> GetOrCreateAsync(IDbConnectionFactory aDb, IClock aClock, CancellationToken aCt = default)
    {
        using var vConnection = aDb.OpenInstallConnection();
        const string vRead = "SELECT DeviceId FROM Installation ORDER BY InstallationId LIMIT 1";

        var vExisting = await vConnection.QueryFirstOrDefaultAsync<string>(
            new CommandDefinition(vRead, cancellationToken: aCt)).ConfigureAwait(false);
        if (vExisting is not null)
        {
            return vExisting;
        }

        // On first run the sign-in and the X-Device-Id header of another call can both find no row. One
        // statement that inserts only into an empty table lets exactly one of them win; every caller then
        // reads the row that was kept, never the id it made itself.
        await vConnection.ExecuteAsync(
            new CommandDefinition(
                "INSERT INTO Installation (DeviceId, CreatedUtc) SELECT @DeviceId, @CreatedUtc WHERE NOT EXISTS (SELECT 1 FROM Installation)",
                new { DeviceId = Guid.NewGuid().ToString("N"), CreatedUtc = aClock.UtcNow.ToString("O") },
                cancellationToken: aCt)).ConfigureAwait(false);

        return await vConnection.QuerySingleAsync<string>(
            new CommandDefinition(vRead, cancellationToken: aCt)).ConfigureAwait(false);
    }
}
