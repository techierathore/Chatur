using System.Data;
using System.Text.Json;
using Chatur.Core.Actions;
using Chatur.Core.Data;
using Dapper;

namespace Chatur.Core.Corrections;

/// <summary>
/// <see cref="ICorrectionActions"/> over the <c>Correction</c> table. <see cref="ListAsync"/> is
/// built (cluster L); the writing methods below are cluster K's — see their own doc comments.
/// </summary>
public sealed class CorrectionActions : ICorrectionActions
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly IDbConnectionFactory objConnections;

    /// <summary>
    /// Creates the action implementation.
    /// </summary>
    /// <param name="aConnections">Opens connections to Chatur's database.</param>
    public CorrectionActions(IDbConnectionFactory aConnections)
    {
        objConnections = aConnections;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Correction>> ListAsync(CancellationToken aCt = default)
    {
        using var vConnection = objConnections.OpenConnection();
        var vRows = await vConnection.QueryAsync<CorrectionRow>(
            new CommandDefinition(
                "SELECT CorrectionId, Target, Before, After, Why, Status, CreatedUtc FROM Correction ORDER BY CreatedUtc DESC",
                cancellationToken: aCt)).ConfigureAwait(false);

        return vRows.Select(ToCorrection).ToList();
    }

    /// <summary>The <c>Target</c> prefix of a rule correction: <c>rule:&lt;RuleId&gt;</c>. A role's target stays its bare code.</summary>
    private const string RulePrefix = "rule:";

    /// <summary>The <c>Target</c> prefix of a step correction: <c>step:&lt;ProcessCode&gt;/&lt;StepCode&gt;</c>.</summary>
    private const string StepPrefix = "step:";

    /// <inheritdoc />
    /// <remarks>
    /// A role's change is a versioned save exactly like <see cref="Roles.RoleActions.SaveAsync"/>
    /// (new <c>Role.Version</c>, a <c>RoleVersionHistory</c> row); a rule or a step has no history
    /// table, so its own <c>Version</c> counts up and the correction row itself holds the old text.
    /// The wording change and the correction row are written in one transaction.
    /// </remarks>
    public async Task<Correction> CorrectWordingAsync(string aKind, string aTarget, string aNewWording, string aReason, CancellationToken aCt = default)
    {
        if (string.IsNullOrWhiteSpace(aReason))
        {
            throw new ArgumentException("A correction needs a reason.", nameof(aReason));
        }

        if (string.IsNullOrWhiteSpace(aNewWording))
        {
            throw new ArgumentException("A correction needs the new wording.", nameof(aNewWording));
        }

        using var vConnection = objConnections.OpenConnection();
        using var vTransaction = vConnection.BeginTransaction();
        var vNowUtc = DateTime.UtcNow.ToString("O");
        string vTargetName;
        string vBefore;

        switch (aKind.Trim().ToLowerInvariant())
        {
            case "role":
            {
                if (aNewWording.Length < 40)
                {
                    throw new ArgumentException("A role's wording must be at least 40 characters.", nameof(aNewWording));
                }

                var vRole = await vConnection.QuerySingleOrDefaultAsync<RoleWordingRow>(new CommandDefinition(
                    "SELECT RoleId, Wording, Version FROM Role WHERE Code = @aTarget",
                    new { aTarget },
                    vTransaction,
                    cancellationToken: aCt)).ConfigureAwait(false)
                    ?? throw new KeyNotFoundException($"No role with code \"{aTarget}\".");

                var vNewVersion = vRole.Version + 1;
                await vConnection.ExecuteAsync(new CommandDefinition(
                    "UPDATE Role SET Wording = @aNewWording, Version = @vNewVersion, ValidFromUtc = @vNowUtc WHERE RoleId = @RoleId",
                    new { aNewWording, vNewVersion, vNowUtc, vRole.RoleId },
                    vTransaction,
                    cancellationToken: aCt)).ConfigureAwait(false);
                await vConnection.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO RoleVersionHistory (RoleId, Version, Wording, ValidFromUtc, WhatChanged)
                    VALUES (@RoleId, @vNewVersion, @aNewWording, @vNowUtc, @WhatChanged)
                    """,
                    new { vRole.RoleId, vNewVersion, aNewWording, vNowUtc, WhatChanged = $"Corrected: {aReason}" },
                    vTransaction,
                    cancellationToken: aCt)).ConfigureAwait(false);

                vTargetName = aTarget;
                vBefore = vRole.Wording;
                break;
            }

            case "rule":
            {
                if (!int.TryParse(aTarget, out var vRuleId))
                {
                    throw new ArgumentException("A rule's target is its numeric id.", nameof(aTarget));
                }

                vBefore = await vConnection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
                    "SELECT Text FROM Rule WHERE RuleId = @vRuleId",
                    new { vRuleId },
                    vTransaction,
                    cancellationToken: aCt)).ConfigureAwait(false)
                    ?? throw new KeyNotFoundException($"No rule with id {vRuleId}.");
                await vConnection.ExecuteAsync(new CommandDefinition(
                    "UPDATE Rule SET Text = @aNewWording, Version = Version + 1 WHERE RuleId = @vRuleId",
                    new { aNewWording, vRuleId },
                    vTransaction,
                    cancellationToken: aCt)).ConfigureAwait(false);

                vTargetName = RulePrefix + vRuleId;
                break;
            }

            case "step":
            {
                var vParts = aTarget.Split('/', 2);
                if (vParts.Length != 2)
                {
                    throw new ArgumentException("A step's target is \"process/step\".", nameof(aTarget));
                }

                vBefore = await vConnection.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
                    "SELECT Text FROM ProcessStepText WHERE ProcessCode = @ProcessCode AND StepCode = @StepCode",
                    new { ProcessCode = vParts[0], StepCode = vParts[1] },
                    vTransaction,
                    cancellationToken: aCt)).ConfigureAwait(false)
                    ?? throw new KeyNotFoundException($"No step \"{aTarget}\".");
                await vConnection.ExecuteAsync(new CommandDefinition(
                    "UPDATE ProcessStepText SET Text = @aNewWording, Version = Version + 1 WHERE ProcessCode = @ProcessCode AND StepCode = @StepCode",
                    new { aNewWording, ProcessCode = vParts[0], StepCode = vParts[1] },
                    vTransaction,
                    cancellationToken: aCt)).ConfigureAwait(false);

                vTargetName = StepPrefix + aTarget;
                break;
            }

            default:
                throw new ArgumentException($"A correction's kind is role, rule or step, not \"{aKind}\".", nameof(aKind));
        }

        var vCorrectionId = await vConnection.ExecuteScalarAsync<long>(new CommandDefinition(
            """
            INSERT INTO Correction (Target, Before, After, Why, Status, CreatedUtc)
            VALUES (@vTargetName, @vBefore, @aNewWording, @aReason, 'Proposed', @vNowUtc);
            SELECT last_insert_rowid();
            """,
            new { vTargetName, vBefore, aNewWording, aReason, vNowUtc },
            vTransaction,
            cancellationToken: aCt)).ConfigureAwait(false);

        vTransaction.Commit();
        return new Correction((int)vCorrectionId, vTargetName, vBefore, aNewWording, aReason, "Proposed", DateTime.Parse(vNowUtc, null, System.Globalization.DateTimeStyles.RoundtripKind));
    }

    /// <summary>A role's id, current wording and version, read with native SQLite widths.</summary>
    private sealed class RoleWordingRow
    {
        public long RoleId { get; set; }

        public string Wording { get; set; } = string.Empty;

        public long Version { get; set; }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A kept correction is in force (REQ-FN-037): keeping one that had been undone puts its new wording back,
    /// in the same transaction, the way the mockup's Keep on an undone row "brings this correction back".
    /// </remarks>
    /// <exception cref="KeyNotFoundException">No correction has <paramref name="aCorrectionId"/>.</exception>
    public async Task KeepAsync(int aCorrectionId, CancellationToken aCt = default)
    {
        using var vConnection = objConnections.OpenConnection();
        using var vTransaction = vConnection.BeginTransaction();
        var vCorrection = await ReadAsync(vConnection, vTransaction, aCorrectionId, aCt).ConfigureAwait(false);
        await SetStatusAsync(vConnection, vTransaction, aCorrectionId, "Kept", aCt).ConfigureAwait(false);
        if (vCorrection.Status == "Undone")
        {
            await PutWordingAsync(vConnection, vTransaction, vCorrection.Target, vCorrection.After, "Correction kept again.", aCt)
                .ConfigureAwait(false);
        }

        vTransaction.Commit();
    }

    /// <inheritdoc />
    /// <remarks>
    /// The wording before the correction is put back, in the same transaction as the status. A role's goes back
    /// as a new, versioned save (the same trail <see cref="Roles.RoleActions.SaveAsync"/> writes), so the history
    /// panel shows the undo honestly rather than silently rewriting the row. A <c>Target</c> that names nothing
    /// Chatur holds still moves to <c>Undone</c>. Undoing an already undone correction changes nothing.
    /// </remarks>
    /// <exception cref="KeyNotFoundException">No correction has <paramref name="aCorrectionId"/>.</exception>
    public async Task UndoAsync(int aCorrectionId, CancellationToken aCt = default)
    {
        using var vConnection = objConnections.OpenConnection();
        using var vTransaction = vConnection.BeginTransaction();
        var vCorrection = await ReadAsync(vConnection, vTransaction, aCorrectionId, aCt).ConfigureAwait(false);
        if (vCorrection.Status == "Undone")
        {
            return;
        }

        await SetStatusAsync(vConnection, vTransaction, aCorrectionId, "Undone", aCt).ConfigureAwait(false);
        await PutWordingAsync(vConnection, vTransaction, vCorrection.Target, vCorrection.Before, "Correction undone.", aCt)
            .ConfigureAwait(false);
        vTransaction.Commit();
    }

    private static async Task<Correction> ReadAsync(IDbConnection aConnection, IDbTransaction aTransaction, int aCorrectionId, CancellationToken aCt)
    {
        var vRow = await aConnection.QuerySingleOrDefaultAsync<CorrectionRow>(new CommandDefinition(
            "SELECT CorrectionId, Target, Before, After, Why, Status, CreatedUtc FROM Correction WHERE CorrectionId = @aCorrectionId",
            new { aCorrectionId },
            aTransaction,
            cancellationToken: aCt)).ConfigureAwait(false);
        return vRow is null ? throw new KeyNotFoundException($"No correction with id {aCorrectionId}.") : ToCorrection(vRow);
    }

    private static Task<int> SetStatusAsync(IDbConnection aConnection, IDbTransaction aTransaction, int aCorrectionId, string aStatus, CancellationToken aCt) =>
        aConnection.ExecuteAsync(new CommandDefinition(
            "UPDATE Correction SET Status = @aStatus WHERE CorrectionId = @aCorrectionId",
            new { aCorrectionId, aStatus },
            aTransaction,
            cancellationToken: aCt));

    /// <summary>
    /// Writes one side of a correction over what its target holds now: a <c>rule:&lt;id&gt;</c>, a
    /// <c>step:&lt;process&gt;/&lt;step&gt;</c>, or a role named by its bare code. Empty wording writes nothing.
    /// </summary>
    private static async Task PutWordingAsync(
        IDbConnection aConnection, IDbTransaction aTransaction, string aTarget, string aWording, string aWhatChanged, CancellationToken aCt)
    {
        if (string.IsNullOrEmpty(aWording))
        {
            return;
        }

        if (aTarget.StartsWith(RulePrefix, StringComparison.Ordinal)
            && int.TryParse(aTarget.AsSpan(RulePrefix.Length), out var vRuleId))
        {
            await aConnection.ExecuteAsync(new CommandDefinition(
                "UPDATE Rule SET Text = @aWording, Version = Version + 1 WHERE RuleId = @vRuleId",
                new { aWording, vRuleId },
                aTransaction,
                cancellationToken: aCt)).ConfigureAwait(false);
            return;
        }

        if (aTarget.StartsWith(StepPrefix, StringComparison.Ordinal))
        {
            var vParts = aTarget[StepPrefix.Length..].Split('/', 2);
            if (vParts.Length == 2)
            {
                await aConnection.ExecuteAsync(new CommandDefinition(
                    "UPDATE ProcessStepText SET Text = @aWording, Version = Version + 1 WHERE ProcessCode = @ProcessCode AND StepCode = @StepCode",
                    new { aWording, ProcessCode = vParts[0], StepCode = vParts[1] },
                    aTransaction,
                    cancellationToken: aCt)).ConfigureAwait(false);
            }

            return;
        }

        var vRole = await aConnection.QuerySingleOrDefaultAsync<RoleWordingRow>(new CommandDefinition(
            "SELECT RoleId, Wording, Version FROM Role WHERE Code = @aTarget",
            new { aTarget },
            aTransaction,
            cancellationToken: aCt)).ConfigureAwait(false);
        if (vRole is null)
        {
            return;
        }

        var vNewVersion = vRole.Version + 1;
        var vNowUtc = DateTime.UtcNow.ToString("O");
        await aConnection.ExecuteAsync(new CommandDefinition(
            "UPDATE Role SET Wording = @aWording, Version = @vNewVersion, ValidFromUtc = @vNowUtc WHERE RoleId = @RoleId",
            new { aWording, vNewVersion, vNowUtc, vRole.RoleId },
            aTransaction,
            cancellationToken: aCt)).ConfigureAwait(false);
        await aConnection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO RoleVersionHistory (RoleId, Version, Wording, ValidFromUtc, WhatChanged)
            VALUES (@RoleId, @vNewVersion, @aWording, @vNowUtc, @aWhatChanged)
            """,
            new { vRole.RoleId, vNewVersion, aWording, vNowUtc, aWhatChanged },
            aTransaction,
            cancellationToken: aCt)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<string> ExportSeedAsync(CancellationToken aCt = default)
    {
        using var vConnection = objConnections.OpenConnection();
        var vKept = (await vConnection.QueryAsync<SeedRow>(new CommandDefinition(
            "SELECT Target, After, Why FROM Correction WHERE Status = 'Kept' ORDER BY CreatedUtc",
            cancellationToken: aCt)).ConfigureAwait(false)).ToList();

        var vFile = new
        {
            schema = "chatur-corrections-seed",
            version = 1,
            exportedUtc = DateTime.UtcNow.ToString("O"),
            corrections = vKept
        };
        return JsonSerializer.Serialize(vFile, JsonOptions);
    }

    /// <summary>One kept correction's own shape in the seed export.</summary>
    private sealed class SeedRow
    {
        public string Target { get; set; } = string.Empty;

        public string? After { get; set; }

        public string Why { get; set; } = string.Empty;
    }

    /// <summary>
    /// Turns a SQLite row (whose <c>INTEGER</c> column always comes back as <see cref="long"/>, and
    /// whose <c>CreatedUtc</c> is stored as <c>TEXT</c>) into <see cref="Correction"/>. Dapper's
    /// constructor-based materialisation for a record needs an exact type match, so a plain
    /// <c>QueryAsync&lt;Correction&gt;</c> throws <see cref="InvalidOperationException"/> — this row
    /// type plus a narrowing cast and an explicit parse is the fix.
    /// </summary>
    private static Correction ToCorrection(CorrectionRow aRow) =>
        new(
            (int)aRow.CorrectionId,
            aRow.Target,
            aRow.Before,
            aRow.After,
            aRow.Why,
            aRow.Status,
            DateTime.Parse(aRow.CreatedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind));

    /// <summary>One <c>Correction</c> row, read with its native SQLite column widths.</summary>
    private sealed class CorrectionRow
    {
        public long CorrectionId { get; set; }

        public string Target { get; set; } = string.Empty;

        public string Before { get; set; } = string.Empty;

        public string After { get; set; } = string.Empty;

        public string Why { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;

        public string CreatedUtc { get; set; } = string.Empty;
    }
}
