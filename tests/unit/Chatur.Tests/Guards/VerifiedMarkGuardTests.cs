using Chatur.Core.Guards;
using Chatur.Tests.Support;
using Xunit;

namespace Chatur.Tests.Guards;

/// <summary>Tests that only a role holding "mark-verified" can write "Verified" into a checklist (REQ-FN-030).</summary>
public sealed class VerifiedMarkGuardTests : MigratedDatabaseFixture
{
    private const string Before = "## Requirements Status\n\n| ID | Requirement | Status | % | Remarks |\n|----|----|----|----|----|\n| REQ-FN-001 | One | In Progress | 50% | |\n| REQ-FN-002 | Two | Verified | 100% | |\n\n- **REQ-FN-001** — One.\n";

    /// <summary>When any role but the Verifier writes "Verified" into a row, then it is refused and the reason names the row.</summary>
    [Theory(DisplayName = "REQ-FN-030 the guard refuses a Verified mark from every other role")]
    [InlineData("analyst")]
    [InlineData("architect")]
    [InlineData("flow-master")]
    public async Task EveryOtherRoleIsRefused(string aRole)
    {
        var vResult = await EvaluateAsync(aRole, "docs/App-Checklist.md", Before.Replace("In Progress | 50%", "Verified | 100%"));

        Assert.False(vResult.Allowed);
        Assert.Contains("REQ-FN-001", vResult.RefusalReason);
        Assert.Contains("Only the Verifier", vResult.RefusalReason);
    }

    /// <summary>When the Verifier makes the same edit, then it is allowed.</summary>
    [Fact(DisplayName = "REQ-FN-030 the guard allows the Verifier's mark")]
    public async Task TheVerifierIsAllowed()
    {
        var vResult = await EvaluateAsync("verifier", "docs/App-Checklist.md", Before.Replace("In Progress | 50%", "Verified | 100%"));

        Assert.True(vResult.Allowed, vResult.RefusalReason);
    }

    /// <summary>When a role that may edit changes a checklist without marking anything verified, then it is allowed.</summary>
    [Fact(DisplayName = "REQ-FN-030 the guard leaves other checklist edits alone")]
    public async Task OtherChecklistEditsPass()
    {
        var vResult = await EvaluateAsync("flow-master", "docs/App-Checklist.md", Before.Replace("In Progress | 50%", "Implemented | 75%"));

        Assert.True(vResult.Allowed, vResult.RefusalReason);
    }

    /// <summary>When the mark is written another way (bold, detail bullet, pre-existing, new row, other case of the name), then it is refused.</summary>
    [Theory(DisplayName = "REQ-FN-030 the guard refuses a mark however it is written")]
    [InlineData("docs/App-Checklist.md", "In Progress | 50%", "**Verified** | 100%")]
    [InlineData("docs/App-P2-Checklist.md", "In Progress | 50%", "verified (Mac) | 100%")]
    [InlineData("docs/app-checklist.MD", "In Progress | 50%", "Verified | 100%")]
    [InlineData("docs/App-Checklist.md", "In Progress | 50%", "Done (pre-existing) | 100%")]
    [InlineData("docs/App-Checklist.md", "— One.", "— One. — **Verified**")]
    [InlineData("docs/App-Checklist.md", "| REQ-FN-002 |", "| REQ-FN-003 | Three | Verified | 100% | |\n| REQ-FN-002 |")]
    public async Task EveryWayOfWritingItIsRefused(string aPath, string aFrom, string aTo)
    {
        var vResult = await EvaluateAsync("architect", aPath, Before.Replace(aFrom, aTo));

        Assert.False(vResult.Allowed);
    }

    /// <summary>When the same text goes to a file that is not a checklist, then the rule does not apply.</summary>
    [Fact(DisplayName = "REQ-FN-030 the guard applies to checklists only")]
    public async Task OtherFilesPass()
    {
        var vResult = await EvaluateAsync("flow-master", "docs/Notes.md", Before.Replace("In Progress | 50%", "Verified | 100%"));

        Assert.True(vResult.Allowed, vResult.RefusalReason);
    }

    private async Task<GuardResult> EvaluateAsync(string aRole, string aPath, string aAfter)
    {
        var vProjectId = CreateProject("Sample", Path.Combine(TestScratch.Root, $"chatur-mark-{Guid.NewGuid():N}"));
        int vSessionId;
        using (var vConnection = OpenSqlite())
        using (var vCommand = vConnection.CreateCommand())
        {
            vCommand.CommandText = "INSERT INTO Session (ProjectId, RoleId, Mode, State, StartedUtc) VALUES (@ProjectId, @RoleId, 'GoAhead', 'Active', '2026-12-23T00:00:00Z'); SELECT last_insert_rowid();";
            vCommand.Parameters.AddWithValue("@ProjectId", vProjectId);
            vCommand.Parameters.AddWithValue("@RoleId", RoleIdFor(aRole));
            vSessionId = (int)(long)vCommand.ExecuteScalar()!;
        }

        var vGuard = new RoleRightsGuard(CreateFactory());
        return await vGuard.EvaluateAsync(new ToolRequest(vSessionId, "edit-file", $"Edit \"{aPath}\".", aPath, Before, aAfter));
    }
}
