using System.Net;
using System.Net.Sockets;
using Chatur.Core.Actions;
using Chatur.Core.Agent;
using Chatur.Core.Measurements;
using Chatur.Tests.Support;
using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using TechieRag.Models;
using Xunit;

namespace Chatur.Tests.Measurements;

/// <summary>
/// What a measurement record and the Measurements page say when a figure was not measured or a value is not known:
/// REQ-FN-042, REQ-FN-043, REQ-UI-035 and REQ-UI-036 over a real, migrated, temporary database and real files.
/// </summary>
public sealed class UnmeasuredValueTests : MigratedDatabaseFixture
{
    private readonly string objProjectPath = Path.Combine(TestScratch.Root, $"chatur-unmeasured-{Guid.NewGuid():N}");

    /// <summary>
    /// When the model service sends no usage, so TechieRag only estimates, then the session record's token fields are
    /// empty, and they stay empty when a later turn is measured, since a part total is no total (REQ-FN-042).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-042 a turn whose service sent no usage writes the tokens empty, never the estimate")]
    public async Task SendAsyncLeavesTokensEmptyWhenTheServiceSentNoUsage()
    {
        var vProjectId = CreateProject("Silent", objProjectPath);
        var vModel = new ScriptedModel(
            new LlmResponse { Content = "Estimated only.", Usage = new TokenUsage { InputTokens = 900, OutputTokens = 40, IsEstimated = true } },
            new LlmResponse { Content = "Measured.", Usage = new TokenUsage { InputTokens = 10, OutputTokens = 5 } });
        var vSessionId = CreateSessionWithModel(vProjectId);
        var vSut = StepAgentWiring.Agent(CreateFactory(), vModel, objProjectPath);

        await foreach (var _ in vSut.SendAsync(vSessionId, "Hi", null, null, SessionMode.GoAhead))
        {
        }

        await foreach (var _ in vSut.SendAsync(vSessionId, "Again", null, null, SessionMode.GoAhead))
        {
        }

        var vLines = await File.ReadAllLinesAsync(Path.Combine(objProjectPath, "docs", "metrics", "sessions.jsonl"));
        Assert.Equal(2, vLines.Length);
        Assert.All(vLines, aLine => Assert.Contains("\"input_tokens\":null", aLine));
        Assert.All(vLines, aLine => Assert.Contains("\"output_tokens\":null", aLine));
    }

    /// <summary>When the model never answers, then no record of 0 tokens is written for the session (REQ-FN-040, REQ-FN-042).</summary>
    [Fact(DisplayName = "REQ-FN-042 a turn that never reached a model writes no record of nought tokens")]
    public async Task SendAsyncWritesNothingWhenNoModelAnswered()
    {
        var vProjectId = CreateProject("Down", objProjectPath);
        var vModel = new ScriptedModel { FailWith = new HttpRequestException("Connection refused") };
        var vSessionId = CreateSessionWithModel(vProjectId);
        var vSut = StepAgentWiring.Agent(CreateFactory(), vModel, objProjectPath);

        await foreach (var _ in vSut.SendAsync(vSessionId, "Hi", null, null, SessionMode.GoAhead))
        {
        }

        Assert.False(Directory.Exists(Path.Combine(objProjectPath, "docs")));
    }

    /// <summary>When a number cannot be written as JSON, a truth value is neither true nor false, or a gate name is not known, then the whole write is refused (REQ-FN-043).</summary>
    /// <param name="aStream">The stream.</param>
    /// <param name="aField">The field.</param>
    /// <param name="aValue">The value the schema does not know.</param>
    [Theory(DisplayName = "REQ-FN-043 a value the schema does not know is refused and the reason names the field")]
    [InlineData("runs", "cost_usd", "NaN")]
    [InlineData("runs", "tokens_in", "Infinity")]
    [InlineData("misses", "reopened", "yes")]
    [InlineData("gates", "gates_run", "build,vibes")]
    public async Task AppendAsyncRefusesAnUnknownValue(string aStream, string aField, string aValue)
    {
        var vProjectId = CreateProject("Odd", objProjectPath);
        var vActions = new MeasurementActions(CreateFactory(), NullLogger<MeasurementActions>.Instance);

        await vActions.AppendAsync(vProjectId, aStream, new Dictionary<string, string?> { [aField] = aValue });

        Assert.False(Directory.Exists(Path.Combine(objProjectPath, "docs")));
        using var vConnection = CreateFactory().OpenConnection();
        Assert.Contains(aField, vConnection.QuerySingle<string>("SELECT Reason FROM RefusedWrite"));
    }

    /// <summary>When a stream file cannot be read, then the streams still come back and say so, with no throw (REQ-UI-035, REQ-UI-036).</summary>
    [Fact(DisplayName = "REQ-UI-035 a stream file that cannot be read is said to be so and nothing throws")]
    public async Task StreamsAsyncSurvivesAnUnreadableFile()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var vProjectId = CreateProject("Locked", objProjectPath);
        var vActions = new MeasurementActions(CreateFactory(), NullLogger<MeasurementActions>.Instance);
        await vActions.AppendAsync(vProjectId, "runs", new Dictionary<string, string?> { ["cmd"] = "x" });
        var vFile = Path.Combine(objProjectPath, "docs", "metrics", "runs.jsonl");
        File.SetUnixFileMode(vFile, UnixFileMode.None);
        try
        {
            await vActions.AppendAsync(vProjectId, "runs", new Dictionary<string, string?> { ["cmd"] = "y" });
            var vRuns = (await vActions.StreamsAsync(vProjectId)).Single(s => s.Name == "runs.jsonl");

            Assert.Equal(MeasurementActions.Unreadable, vRuns.RecordCount);
            Assert.True(vRuns.LastWriteFailed);
            Assert.Null((await vActions.FolderAsync(vProjectId))!.NewestRunRecord);
        }
        finally
        {
            File.SetUnixFileMode(vFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    /// <summary>When an old record carries its time with an offset, then the newest time is that instant in UTC (REQ-UI-036).</summary>
    [Fact(DisplayName = "REQ-UI-036 the newest time is the same instant whatever offset the record was written with")]
    public async Task StreamsAsyncReadsAnOffsetTimeAsUtc()
    {
        var vProjectId = CreateProject("Offset", objProjectPath);
        Directory.CreateDirectory(Path.Combine(objProjectPath, "docs", "metrics"));
        await File.WriteAllTextAsync(
            Path.Combine(objProjectPath, "docs", "metrics", "runs.jsonl"),
            "{\"at\":\"2026-09-22T14:31:06+05:30\"}\n{\"ts\":\"2026-09-22T10:00:00Z\"}\n");
        var vActions = new MeasurementActions(CreateFactory(), NullLogger<MeasurementActions>.Instance);

        var vRuns = (await vActions.StreamsAsync(vProjectId)).Single(s => s.Name == "runs.jsonl");

        Assert.Equal(new DateTime(2026, 9, 22, 10, 0, 0, DateTimeKind.Utc), vRuns.NewestUtc);
    }

    /// <summary>
    /// When a real OpenAI-compatible service (here one on this machine, sending no usage block) answers through the real
    /// TechieRag provider, then the record's token fields are empty, not TechieRag's estimate (REQ-FN-042).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-042 a real reply with no usage block writes the tokens empty")]
    public async Task SendAsyncLeavesTokensEmptyForARealReplyWithNoUsageBlock()
    {
        using var vPort = new TcpListener(IPAddress.Loopback, 0);
        vPort.Start();
        var vAddress = $"http://127.0.0.1:{((IPEndPoint)vPort.LocalEndpoint).Port}/";
        vPort.Stop();
        using var vService = new HttpListener();
        vService.Prefixes.Add(vAddress);
        vService.Start();
        var vServing = Task.Run(async () =>
        {
            var vContext = await vService.GetContextAsync();
            vContext.Response.ContentType = "text/event-stream";
            await using var vWriter = new StreamWriter(vContext.Response.OutputStream);
            await vWriter.WriteAsync(
                "data: {\"id\":\"1\",\"object\":\"chat.completion.chunk\",\"created\":0,\"model\":\"m\",\"choices\":[{\"index\":0,\"delta\":{\"role\":\"assistant\",\"content\":\"Hello.\"},\"finish_reason\":null}]}\n\n"
                + "data: {\"id\":\"1\",\"object\":\"chat.completion.chunk\",\"created\":0,\"model\":\"m\",\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"stop\"}]}\n\n"
                + "data: [DONE]\n\n");
        });
        var vProjectId = CreateProject("Real", objProjectPath);
        var vSessionId = CreateSessionWithModel(vProjectId, "OpenAICompatible", vAddress + "v1");
        var vSut = StepAgentWiring.Agent(CreateFactory(), new TechieRagLlmProviderFactory(new InMemorySecretStore(), null!, null), objProjectPath);

        await foreach (var _ in vSut.SendAsync(vSessionId, "Hi", null, null, SessionMode.GoAhead))
        {
        }

        await vServing;
        var vLine = Assert.Single(await File.ReadAllLinesAsync(Path.Combine(objProjectPath, "docs", "metrics", "sessions.jsonl")));
        Assert.Contains("\"input_tokens\":null", vLine);
        Assert.Contains("\"output_tokens\":null", vLine);
    }

    private int CreateSessionWithModel(int aProjectId, string aConnector = "Fake", string aAddress = "http://localhost")
    {
        using var vConnection = CreateFactory().OpenConnection();
        var vProviderId = vConnection.ExecuteScalar<long>(
            "INSERT INTO Provider (Name, Connector, SignInMethod, BaseUrl, SecretName, State) VALUES ('Test', @aConnector, 'Key', @aAddress, NULL, 'Connected'); SELECT last_insert_rowid();",
            new { aConnector, aAddress });
        vConnection.Execute("INSERT INTO Model (ProviderId, Tier, Identifier) VALUES (@vProviderId, 1, 'fake-identifier');", new { vProviderId });
        return vConnection.ExecuteScalar<int>(
            "INSERT INTO Session (ProjectId, RoleId, Mode, State, StartedUtc) VALUES (@aProjectId, (SELECT RoleId FROM Role WHERE Code = 'flow-master'), 'GoAhead', 'Active', @vNow); SELECT last_insert_rowid();",
            new { aProjectId, vNow = DateTime.UtcNow.ToString("O") });
    }
}
