using Chatur.Core.Actions;
using Chatur.Core.Data;
using Dapper;

namespace Chatur.Core.Routing;

/// <summary>The models one conversation turn tries, in order, and the tier they were taken from.</summary>
/// <param name="ModelIds">Connected models, the first to try first; empty when no model is connected.</param>
/// <param name="Tier">The tier the turn runs on.</param>
public sealed record TurnRoute(IReadOnlyList<int> ModelIds, int Tier);

/// <summary>
/// The one rule that names the models a conversation turn tries (REQ-FN-018 to REQ-FN-022). The turn's kind of work
/// is <c>write-code</c> once the session holds an approved change, else <c>chat</c>. Its tier is the one Settings ▸
/// Routing set for that kind of work, else the acting agent's own tier. The models are that tier's chain in the
/// stored order; with no connected model in the chain, the first connected model filed under the tier, else any
/// connected model. A model picked by hand (or by Automatic routing) is tried first, followed by the rest of the
/// chain it belongs to.
/// </summary>
public sealed class TurnRoutes
{
    /// <summary>The kind of work a turn does before any change was approved in its session.</summary>
    public const string ChatWorkKind = "chat";

    /// <summary>The kind of work a turn does once a change was approved in its session, and the one failed fixes move up.</summary>
    public const string CodeWorkKind = "write-code";

    private const int DefaultTier = 2;

    private readonly IDbConnectionFactory objConnections;
    private readonly IRoutingActions objRouting;

    /// <summary>Creates the rule over Chatur's database and its routing settings.</summary>
    /// <param name="aConnections">Opens connections to Chatur's database.</param>
    /// <param name="aRouting">The tiers, their chains and the work tiers set on Settings ▸ Routing.</param>
    public TurnRoutes(IDbConnectionFactory aConnections, IRoutingActions aRouting)
    {
        objConnections = aConnections;
        objRouting = aRouting;
    }

    /// <summary>The tier one step stronger than the one given; tier 1 is the strongest and stays tier 1 (REQ-FN-022).</summary>
    /// <param name="aTier">The tier in use.</param>
    public static int StrongerTier(int aTier) => Math.Max(aTier - 1, 1);

    /// <summary>The tier the next turn of a session runs on, before any model is picked by hand.</summary>
    /// <param name="aSessionId">The session.</param>
    /// <param name="aRoleId">The acting agent.</param>
    /// <param name="aCt">Cancels the read.</param>
    public async Task<int> TierAsync(int aSessionId, int aRoleId, CancellationToken aCt = default)
    {
        var vWorkTiers = await objRouting.WorkTiersAsync(aCt).ConfigureAwait(false);

        using var vConnection = objConnections.OpenConnection();
        var vHasApprovedChange = await vConnection.ExecuteScalarAsync<long>(new CommandDefinition(
            "SELECT COUNT(*) FROM Change WHERE SessionId = @aSessionId AND Status = 'Approved';",
            new { aSessionId },
            cancellationToken: aCt)).ConfigureAwait(false) > 0;
        if (vWorkTiers.TryGetValue(vHasApprovedChange ? CodeWorkKind : ChatWorkKind, out var vSet))
        {
            return vSet;
        }

        return await vConnection.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT Tier FROM Role WHERE RoleId = @aRoleId;",
            new { aRoleId },
            cancellationToken: aCt)).ConfigureAwait(false) ?? DefaultTier;
    }

    /// <summary>The models the next turn of a session tries, in order.</summary>
    /// <param name="aSessionId">The session.</param>
    /// <param name="aRoleId">The acting agent.</param>
    /// <param name="aPickedModelId">The model chosen by hand or by Automatic routing, or <see langword="null"/>.</param>
    /// <param name="aCt">Cancels the read.</param>
    public async Task<TurnRoute> ForTurnAsync(int aSessionId, int aRoleId, int? aPickedModelId, CancellationToken aCt = default)
    {
        var vTier = await TierAsync(aSessionId, aRoleId, aCt).ConfigureAwait(false);
        var vChains = await objRouting.TiersAsync(aCt).ConfigureAwait(false);

        using var vConnection = objConnections.OpenConnection();
        var vConnected = (await vConnection.QueryAsync<ModelRow>(new CommandDefinition(
            "SELECT m.ModelId, m.Tier FROM Model m JOIN Provider p ON p.ProviderId = m.ProviderId WHERE p.State = 'Connected' ORDER BY m.ModelId;",
            cancellationToken: aCt)).ConfigureAwait(false)).ToList();
        var vConnectedIds = vConnected.Select(aRow => (int)aRow.ModelId).ToHashSet();

        IReadOnlyList<int> ChainOf(int aTier) =>
            (vChains.FirstOrDefault(aChain => aChain.Tier == aTier)?.ModelIdsInOrder ?? [])
                .Where(vConnectedIds.Contains).Distinct().ToList();

        if (aPickedModelId is int vPicked)
        {
            // A model picked by hand is used even if its service is marked as not answering: the owner asked for it.
            var vFiledTier = await vConnection.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(
                "SELECT Tier FROM Model WHERE ModelId = @vPicked;", new { vPicked }, cancellationToken: aCt)).ConfigureAwait(false);
            if (vFiledTier is not null)
            {
                var vPickedTier = ChainOf(vTier).Contains(vPicked)
                    ? vTier
                    : vChains.FirstOrDefault(aChain => aChain.ModelIdsInOrder.Contains(vPicked))?.Tier ?? vFiledTier.Value;
                return new TurnRoute([vPicked, .. ChainOf(vPickedTier).Where(aId => aId != vPicked)], vPickedTier);
            }
        }

        var vChain = ChainOf(vTier);
        if (vChain.Count > 0)
        {
            return new TurnRoute(vChain, vTier);
        }

        var vFallback = vConnected.FirstOrDefault(aRow => aRow.Tier == vTier) ?? vConnected.FirstOrDefault();
        return new TurnRoute(vFallback is null ? [] : [(int)vFallback.ModelId], vTier);
    }

    private sealed class ModelRow
    {
        public long ModelId { get; set; }

        public long Tier { get; set; }
    }
}
