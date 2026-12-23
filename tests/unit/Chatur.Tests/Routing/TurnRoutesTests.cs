using Chatur.Core.Routing;
using Chatur.Tests.Support;
using Dapper;
using Xunit;

namespace Chatur.Tests.Routing;

/// <summary>The rule that names the models a conversation turn tries (REQ-FN-018 to REQ-FN-022).</summary>
public sealed class TurnRoutesTests : MigratedDatabaseFixture
{
    /// <summary>When the agent's tier is set, then the turn takes that tier's chain, whatever tier the models are filed under (REQ-FN-018).</summary>
    [Fact]
    public async Task AgentTierChain()
    {
        var vFiledStrong = InsertModel(1, "filed-strong");
        var vInChain = InsertModel(2, "in-chain");
        var vRouting = new RoutingActions(CreateFactory());
        await vRouting.ReorderChainAsync(3, [vInChain]);
        await vRouting.SetRoleTierAsync(RoleIdFor("analyst"), 3);

        var vRoute = await new TurnRoutes(CreateFactory(), vRouting).ForTurnAsync(Session(), RoleIdFor("analyst"), null);

        Assert.Equal(3, vRoute.Tier);
        Assert.Equal([vInChain], vRoute.ModelIds);
        Assert.DoesNotContain(vFiledStrong, vRoute.ModelIds);
    }

    /// <summary>When chat is set to a tier, then it wins over the agent's tier for a chat turn (REQ-FN-019).</summary>
    [Fact]
    public async Task WorkKindWins()
    {
        var vStrong = InsertModel(2, "strong");
        var vLocal = InsertModel(2, "local");
        var vRouting = new RoutingActions(CreateFactory());
        await vRouting.ReorderChainAsync(1, [vStrong]);
        await vRouting.ReorderChainAsync(3, [vLocal]);
        await vRouting.SetRoleTierAsync(RoleIdFor("analyst"), 1);
        await vRouting.SetWorkTierAsync(TurnRoutes.ChatWorkKind, 3);

        var vRoute = await new TurnRoutes(CreateFactory(), vRouting).ForTurnAsync(Session(), RoleIdFor("analyst"), null);

        Assert.Equal([vLocal], vRoute.ModelIds);
    }

    /// <summary>When a tier's chain is reordered, then the turn tries the models in the new order, the first one too (REQ-FN-020).</summary>
    [Fact]
    public async Task ChainOrder()
    {
        var vFirst = InsertModel(2, "first");
        var vSecond = InsertModel(2, "second");
        var vThird = InsertModel(2, "third");
        var vRouting = new RoutingActions(CreateFactory());
        await vRouting.SetRoleTierAsync(RoleIdFor("analyst"), 2);
        await vRouting.ReorderChainAsync(2, [vThird, vFirst, vSecond]);

        var vRoute = await new TurnRoutes(CreateFactory(), vRouting).ForTurnAsync(Session(), RoleIdFor("analyst"), null);

        Assert.Equal([vThird, vFirst, vSecond], vRoute.ModelIds);
    }

    /// <summary>When a model is picked, then it is tried first and the rest of its chain follows (REQ-FN-021).</summary>
    [Fact]
    public async Task PickedFirst()
    {
        var vFirst = InsertModel(2, "first");
        var vSecond = InsertModel(2, "second");
        var vRouting = new RoutingActions(CreateFactory());
        await vRouting.ReorderChainAsync(3, [vFirst, vSecond]);

        var vRoute = await new TurnRoutes(CreateFactory(), vRouting).ForTurnAsync(Session(), RoleIdFor("analyst"), vSecond);

        Assert.Equal([vSecond, vFirst], vRoute.ModelIds);
        Assert.Equal(3, vRoute.Tier);
    }

    /// <summary>When the session holds an approved change, then its turns are write-code work and take that tier (REQ-FN-022).</summary>
    [Fact]
    public async Task ApprovedChangeIsCodeWork()
    {
        var vSession = Session();
        var vRouting = new RoutingActions(CreateFactory());
        await vRouting.SetWorkTierAsync(TurnRoutes.ChatWorkKind, 3);
        await vRouting.SetWorkTierAsync(TurnRoutes.CodeWorkKind, 1);
        var vSut = new TurnRoutes(CreateFactory(), vRouting);
        Assert.Equal(3, await vSut.TierAsync(vSession, RoleIdFor("analyst")));

        using (var vConnection = OpenSqlite())
        {
            vConnection.Execute(
                "INSERT INTO Change (SessionId, FilePath, Before, After, Status) VALUES (@vSession, 'a.cs', 'a', 'b', 'Approved');",
                new { vSession });
        }

        Assert.Equal(1, await vSut.TierAsync(vSession, RoleIdFor("analyst")));
    }

    /// <summary>When a tier climbs, then it goes to the stronger tier, and tier 1 stays tier 1 (REQ-FN-022).</summary>
    [Theory]
    [InlineData(3, 2)]
    [InlineData(2, 1)]
    [InlineData(1, 1)]
    public void StrongerIsLower(int aTier, int aExpected) => Assert.Equal(aExpected, TurnRoutes.StrongerTier(aTier));

    private int InsertModel(int aTier, string aIdentifier)
    {
        using var vConnection = OpenSqlite();
        var vProviderId = vConnection.ExecuteScalar<int>(
            "INSERT INTO Provider (Name, Connector, SignInMethod, BaseUrl, State) VALUES (@aIdentifier, 'Test', 'Key', 'http://localhost', 'Connected'); SELECT last_insert_rowid();",
            new { aIdentifier });
        return vConnection.ExecuteScalar<int>(
            "INSERT INTO Model (ProviderId, Tier, Identifier) VALUES (@vProviderId, @aTier, @aIdentifier); SELECT last_insert_rowid();",
            new { vProviderId, aTier, aIdentifier });
    }

    private int Session()
    {
        using var vConnection = OpenSqlite();
        var vProjectId = CreateProject("p", $"/nowhere/{Guid.NewGuid():N}");
        return vConnection.ExecuteScalar<int>(
            "INSERT INTO Session (ProjectId, RoleId, Mode, State, StartedUtc) VALUES (@vProjectId, @vRoleId, 'GoAhead', 'Active', '2026-01-01T00:00:00Z'); SELECT last_insert_rowid();",
            new { vProjectId, vRoleId = RoleIdFor("analyst") });
    }
}
