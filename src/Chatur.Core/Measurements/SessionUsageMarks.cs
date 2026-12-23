using System.Data;
using System.Globalization;
using Dapper;

namespace Chatur.Core.Measurements;

/// <summary>
/// Remembers that a chat session made a model call whose tokens were not measured (the service sent no usage, or the
/// reply was cut off before it could), so the session's record leaves its token fields empty instead of writing
/// TechieRag's estimate or a part total as the figure (REQ-FN-042, BRD-76). Kept in <c>Setting</c> so it holds for every
/// later turn of the session, also after a restart.
/// </summary>
public static class SessionUsageMarks
{
    /// <summary>Marks the session's token total as not measured.</summary>
    /// <param name="aConnection">The account's database.</param>
    /// <param name="aSessionId">The session.</param>
    /// <param name="aCt">Cancels the write.</param>
    public static Task MarkUnmeasuredAsync(IDbConnection aConnection, int aSessionId, CancellationToken aCt = default) =>
        aConnection.ExecuteAsync(new CommandDefinition(
            "INSERT OR IGNORE INTO Setting (Key, Value) VALUES (@vKey, '1');",
            new { vKey = KeyOf(aSessionId) },
            cancellationToken: aCt));

    /// <summary>Whether any call of the session went unmeasured.</summary>
    /// <param name="aConnection">The account's database.</param>
    /// <param name="aSessionId">The session.</param>
    /// <param name="aCt">Cancels the read.</param>
    public static async Task<bool> IsUnmeasuredAsync(IDbConnection aConnection, int aSessionId, CancellationToken aCt = default) =>
        await aConnection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM Setting WHERE Key = @vKey;",
            new { vKey = KeyOf(aSessionId) },
            cancellationToken: aCt)).ConfigureAwait(false) > 0;

    private static string KeyOf(int aSessionId) => $"Session.UsageUnmeasured.{aSessionId.ToString(CultureInfo.InvariantCulture)}";
}
