using System.Data;
using System.Net;
using System.Runtime.CompilerServices;
using Chatur.Core.Actions;
using Chatur.Core.Agent;
using Chatur.Core.Corrections;
using Chatur.Core.Data;
using Chatur.Core.Guards;
using Chatur.Core.Measurements;
using Chatur.Core.Platform;
using Chatur.Core.Routing;
using ChaturDb;
using Dapper;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Data.Sqlite;
using TechieRag.Abstractions;
using TechieRag.Models;
using Xunit;

namespace Chatur.Tests;

/// <summary>
/// Tests <see cref="AgentActions"/> against a real, temporary SQLite database (migrated and seeded
/// exactly as a real installation is) and a fake chat client instead of a real TechieRag provider and
/// network call (Coding Standards §Testability; "unit-test the loop with a fake chat client").
/// Exercises REQ-FN-024 through REQ-FN-027, REQ-FN-031, REQ-FN-032 and REQ-FN-036 — the guard
/// pipeline in these tests is the real <see cref="RoleRightsGuard"/>/<see cref="AskMeFirstGuard"/>/
/// <see cref="SourceControlRefusalGuard"/>, not a fake, so a test failure here would be a real guard
/// regression, not a fake one agreeing with itself.
/// </summary>
public sealed class AgentActionsTests : IDisposable
{
    private readonly string objDatabasePath = Path.Combine(Chatur.Tests.Support.TestScratch.Root, $"chatur-agent-tests-{Guid.NewGuid():N}.db");
    private readonly TestDbConnectionFactory objDb;
    private readonly GuardPipeline objGuards;
    private readonly FakeFileActions objFiles = new();
    private readonly FakeProcessLauncher objProcessLauncher = new();
    private readonly ICorrectionActions objCorrections;
    private readonly IMeasurementActions objMeasurements;

    public AgentActionsTests()
    {
        var vConnectionString = $"Data Source={objDatabasePath}";
        var vResult = ChaturDbMigrator.Migrate(vConnectionString);
        Assert.True(vResult.Successful, vResult.Error?.Message);

        objDb = new TestDbConnectionFactory(vConnectionString);
        objCorrections = new CorrectionActions(objDb);
        objMeasurements = new MeasurementActions(objDb, NullLogger<MeasurementActions>.Instance);
        objGuards = new GuardPipeline(new IToolGuard[]
        {
            new RoleRightsGuard(objDb),
            new AskMeFirstGuard(objDb),
            new SourceControlRefusalGuard(),
        });
    }

    /// <summary>
    /// When the model answers with no tool call, then the reply's text is handed back piece by piece
    /// (REQ-FN-027), the final piece names the model that produced it (REQ-FN-026) and carries the
    /// real token count, and the reply is on record for the session (REQ-FN-025, REQ-FN-032).
    /// </summary>
    [Fact]
    public async Task SendAsyncAnswersWithTheModelsReplyWhenNoToolIsUsed()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-a");
        var vRoleId = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);

        var vProvider = new FakeLlmProvider(
            new LlmResponse { Content = "Hello there.", Usage = new TokenUsage { InputTokens = 10, OutputTokens = 5 } });
        var vSut = CreateSut(vProvider);

        var vChunks = new List<AgentReplyChunk>();
        await foreach (var vChunk in vSut.SendAsync(vSessionId, "Hi", null, null, SessionMode.GoAhead))
        {
            vChunks.Add(vChunk);
        }

        Assert.Equal("Hello there.", string.Concat(vChunks.Select(c => c.TextDelta)));
        Assert.True(vChunks[^1].IsFinal);
        Assert.Equal("fake-model", vChunks[^1].ModelName);
        Assert.Equal(15, vChunks[^1].TokensUsed);
    }

    /// <summary>
    /// When the session is in "go ahead" and the acting role may edit files, then an <c>edit-file</c>
    /// tool call passes the guards, writes the file for real and is recorded as an approved change
    /// (REQ-FN-025, REQ-FN-036).
    /// </summary>
    [Fact]
    public async Task SendAsyncWritesTheFileWhenGoAheadAllowsTheEdit()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-b");
        var vRoleId = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);

        var vProvider = new FakeLlmProvider(
            new LlmResponse
            {
                ToolCalls = [new ToolCall { Id = "call-1", Name = AgentToolNames.EditFile, ArgumentsJson = """{"path":"a.txt","content":"new text"}""" }],
                Usage = new TokenUsage()
            },
            new LlmResponse { Content = "Done.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } });
        var vSut = CreateSut(vProvider);

        await foreach (var _ in vSut.SendAsync(vSessionId, "Please edit a.txt", null, null, SessionMode.GoAhead))
        {
        }

        Assert.Contains(objFiles.Saved, s => s.ProjectId == vProjectId && s.Path == "a.txt" && s.Content == "new text");
        Assert.Equal("Approved", ReadChangeStatus(vSessionId));
    }

    /// <summary>
    /// When the owner picks a different role in the composer than the one the session started with,
    /// then that role is the one acting: its rights decide the guard (the Analyst may not edit, the
    /// flow master may), and the session records the new role (REQ-FN-024, fix 2026-10-01).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-024 the role picked in the composer is the role acting")]
    public async Task SendAsyncActsAsThePickedRole()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-picked-role");
        var vAnalyst = GetRoleId("analyst");
        var vFlowMaster = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vAnalyst, SessionMode.GoAhead);

        var vProvider = new FakeLlmProvider(
            new LlmResponse
            {
                ToolCalls = [new ToolCall { Id = "call-1", Name = AgentToolNames.EditFile, ArgumentsJson = """{"path":"a.txt","content":"picked"}""" }],
                Usage = new TokenUsage()
            },
            new LlmResponse { Content = "Done.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } });
        var vSut = CreateSut(vProvider);

        await foreach (var _ in vSut.SendAsync(vSessionId, "Please edit a.txt", vFlowMaster, null, SessionMode.GoAhead))
        {
        }

        Assert.Contains(objFiles.Saved, s => s.ProjectId == vProjectId && s.Path == "a.txt" && s.Content == "picked");
        var vSession = Assert.Single(await vSut.SessionsAsync(vProjectId));
        Assert.Equal("Flow master", vSession.RoleName, ignoreCase: true);
    }

    /// <summary>
    /// When the owner changes the agent in the middle of a conversation, then the reply written before the
    /// change still names the agent that wrote it, and the reply after names the new one; only the
    /// conversation itself moves to the new agent (REQ-FN-024, MISS-Chatur-20261115-03).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-024 an earlier reply keeps the agent that wrote it after the agent is changed")]
    public async Task EarlierReplyKeepsItsAgentAfterTheAgentIsChanged()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-reply-agent");
        var vAnalyst = GetRoleId("analyst");
        var vFlowMaster = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vAnalyst, SessionMode.GoAhead);

        var vSut = CreateSut(new FakeLlmProvider(
            new LlmResponse { Content = "From the analyst.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } },
            new LlmResponse { Content = "From the flow master.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } }));

        await foreach (var _ in vSut.SendAsync(vSessionId, "First question", vAnalyst, null, SessionMode.GoAhead))
        {
        }

        await foreach (var _ in vSut.SendAsync(vSessionId, "Second question", vFlowMaster, null, SessionMode.GoAhead))
        {
        }

        var vDetail = await vSut.ContinueSessionAsync(vSessionId);
        var vReplies = vDetail.Events.Where(e => e.Kind == "assistant").ToList();

        Assert.Equal(2, vReplies.Count);
        Assert.Equal("Analyst", vReplies[0].RoleName, ignoreCase: true);
        Assert.Equal("Flow master", vReplies[1].RoleName, ignoreCase: true);
        Assert.Equal("Flow master", vDetail.Summary.RoleName, ignoreCase: true);
    }

    /// <summary>
    /// When the session is in "ask me first", then the same <c>edit-file</c> tool call is refused by
    /// <see cref="AskMeFirstGuard"/>, nothing is written to disk, and the agent loop turns the
    /// refusal into a proposed <c>Change</c> row instead of only a refusal (REQ-FN-035).
    /// </summary>
    [Fact]
    public async Task SendAsyncHoldsTheEditForApprovalWhenAskFirst()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-c");
        var vRoleId = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.AskFirst);

        var vProvider = new FakeLlmProvider(
            new LlmResponse
            {
                ToolCalls = [new ToolCall { Id = "call-1", Name = AgentToolNames.EditFile, ArgumentsJson = """{"path":"b.txt","content":"proposed"}""" }],
                Usage = new TokenUsage()
            },
            new LlmResponse { Content = "I've proposed the change.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } });
        var vSut = CreateSut(vProvider);

        await foreach (var _ in vSut.SendAsync(vSessionId, "Edit b.txt", null, null, SessionMode.AskFirst))
        {
        }

        Assert.DoesNotContain(objFiles.Saved, s => s.Path == "b.txt");
        Assert.Equal("Proposed", ReadChangeStatus(vSessionId));
        Assert.True(CountSessionEvents(vSessionId, "refusal") >= 1);
    }

    /// <summary>
    /// When a model asks to run a source-control command, then <see cref="SourceControlRefusalGuard"/>
    /// refuses it with no exception, and the refusal — not a source-control call — is what is
    /// recorded (REQ-UI-033, REQ-FN-036).
    /// </summary>
    [Fact]
    public async Task SendAsyncRefusesASourceControlToolCall()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-d");
        var vRoleId = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);

        var vProvider = new FakeLlmProvider(
            new LlmResponse
            {
                ToolCalls = [new ToolCall { Id = "call-1", Name = AgentToolNames.RunSourceControl, ArgumentsJson = """{"command":"commit"}""" }],
                Usage = new TokenUsage()
            },
            new LlmResponse { Content = "I cannot run that.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } });
        var vSut = CreateSut(vProvider);

        await foreach (var _ in vSut.SendAsync(vSessionId, "commit please", null, null, SessionMode.GoAhead))
        {
        }

        using var vConnection = objDb.OpenConnection();
        var vReason = vConnection.QuerySingleOrDefault<string>(
            "SELECT Payload FROM SessionEvent WHERE Kind = 'refusal' AND SessionId = @vSessionId;", new { vSessionId });
        Assert.NotNull(vReason);
        Assert.Contains("source-control", vReason, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// REQ-UI-030 "a role may only do what its rights allow", proven end to end with no live model:
    /// when the acting role's rights refuse a tool (the Analyst, seeded with <c>edit-file</c> off in
    /// <c>0002-SeedRoles.sql</c>, asks to edit a file), then <see cref="RoleRightsGuard"/> — the real
    /// guard, not a fake — refuses it through the same <see cref="GuardPipeline"/> every tool call
    /// passes (REQ-FN-036), the file is untouched, no <c>Change</c> row is created at all (unlike the
    /// "ask me first" hold, this is a hard refusal, not something waiting for approval), and the
    /// refusal is recorded as a <c>SessionEvent</c> of <c>Kind = "refusal"</c> — the exact row
    /// <c>AgentActions.ActivityAsync</c> reads and the Workbench activity panel renders (REQ-UI-022).
    /// </summary>
    [Fact]
    public async Task SendAsyncRefusesAnEditWhenTheRoleHasNoRightToIt()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-e");
        var vRoleId = GetRoleId("analyst");
        InsertConnectedModel(3);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);

        var vProvider = new FakeLlmProvider(
            new LlmResponse
            {
                ToolCalls = [new ToolCall { Id = "call-1", Name = AgentToolNames.EditFile, ArgumentsJson = """{"path":"c.txt","content":"x"}""" }],
                Usage = new TokenUsage()
            },
            new LlmResponse { Content = "I cannot edit files.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } });
        var vSut = CreateSut(vProvider);

        await foreach (var _ in vSut.SendAsync(vSessionId, "edit c.txt", null, null, SessionMode.GoAhead))
        {
        }

        Assert.DoesNotContain(objFiles.Saved, s => s.Path == "c.txt");

        using var vConnection = objDb.OpenConnection();
        var vChangeCount = vConnection.ExecuteScalar<long>("SELECT COUNT(*) FROM Change WHERE SessionId = @vSessionId;", new { vSessionId });
        Assert.Equal(0, vChangeCount);

        Assert.Equal(1, CountSessionEvents(vSessionId, "refusal"));
        var vRefusalPayload = vConnection.QuerySingleOrDefault<string>(
            "SELECT Payload FROM SessionEvent WHERE SessionId = @vSessionId AND Kind = 'refusal';", new { vSessionId });
        Assert.NotNull(vRefusalPayload);

        // The activity panel is exactly ActivityAsync's own stream of non-conversation SessionEvent
        // rows (REQ-UI-022) — proving the refusal reaches that stream, not only the SessionEvent
        // table, is what makes REQ-UI-030's "the refusal is shown" honest rather than assumed.
        var vActivity = new List<ActivityEvent>();
        using var vActivityCts = new CancellationTokenSource();
        await foreach (var vEvent in vSut.ActivityAsync(vSessionId, vActivityCts.Token))
        {
            vActivity.Add(vEvent);
            if (vActivity.Count >= 1)
            {
                vActivityCts.Cancel();
            }
        }

        var vRefusalActivity = Assert.Single(vActivity, e => e.Kind == "refusal");
        Assert.False(vRefusalActivity.Succeeded);
    }

    /// <summary>
    /// When the chosen model (first in its tier's own fallback chain, REQ-FN-020) is rate-limited,
    /// then <see cref="AgentActions.SendAsync"/> steps aside to the next model in that chain and the
    /// reply names the model that actually answered — not the one that was limited (REQ-FN-021,
    /// REQ-FN-026). Also asserts an activity event records which model stepped aside and why, since
    /// REQ-FN-021 says Chatur "says which model answered", and the activity panel (REQ-UI-022) is
    /// where that would be seen.
    /// </summary>
    [Fact]
    public async Task SendAsyncStepsAsideToTheNextModelInTheChainWhenTheFirstIsRateLimited()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-j");
        var vRoleId = GetRoleId("flow-master");
        var vLimitedModelId = InsertConnectedModel(2, "model-limited", "Limited Provider");
        var vFallbackModelId = InsertConnectedModel(2, "model-fallback", "Fallback Provider");

        var vRouting = new RoutingActions(objDb);
        await vRouting.ReorderChainAsync(2, [vLimitedModelId, vFallbackModelId]);

        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);

        var vLimitedProvider = new FakeLlmProvider(new HttpRequestException("Rate limited by upstream.", null, HttpStatusCode.TooManyRequests))
        {
            ModelNameOverride = "model-limited"
        };
        var vFallbackProvider = new FakeLlmProvider(new LlmResponse { Content = "Answered by the fallback.", Usage = new TokenUsage { InputTokens = 2, OutputTokens = 2 } })
        {
            ModelNameOverride = "model-fallback"
        };

        var vFactory = new RoutingFakeLlmProviderFactory(new Dictionary<int, ILlmProvider>
        {
            [vLimitedModelId] = vLimitedProvider,
            [vFallbackModelId] = vFallbackProvider,
        });

        var vSut = new AgentActions(objDb, new AgentSessionRegistry(), objGuards, vFactory, objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), vRouting);

        var vChunks = new List<AgentReplyChunk>();
        await foreach (var vChunk in vSut.SendAsync(vSessionId, "Hi", null, vLimitedModelId, SessionMode.GoAhead))
        {
            vChunks.Add(vChunk);
        }

        Assert.Equal("Answered by the fallback.", string.Concat(vChunks.Select(c => c.TextDelta)));
        Assert.Equal("model-fallback", vChunks[^1].ModelName);

        using var vConnection = objDb.OpenConnection();
        var vSteppingAsideNote = vConnection.QuerySingleOrDefault<string>(
            "SELECT Payload FROM SessionEvent WHERE SessionId = @vSessionId AND Kind = 'tool' AND Payload LIKE '%limited or unavailable%';",
            new { vSessionId });
        Assert.NotNull(vSteppingAsideNote);
    }

    /// <summary>
    /// REQ-FN-071: when automatic routing picks a model for a turn, then that model answers, even though the role's own
    /// tier would have used another; REQ-FN-072: when it picks none (routing off, or the small model failed), then the
    /// role's tier decides as before; and a model the owner chose in the composer is never overridden.
    /// </summary>
    [Fact]
    public async Task SendAsyncUsesTheAutoRoutedModelElseTheTierModel()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-auto");
        var vRoleId = GetRoleId("flow-master");
        var vTierModelId = InsertConnectedModel(1, "tier-model", "Tier Provider");
        var vRoutedModelId = InsertConnectedModel(3, "routed-model", "Routed Provider");
        var vFactory = new RoutingFakeLlmProviderFactory(new Dictionary<int, ILlmProvider>
        {
            [vTierModelId] = new FakeLlmProvider(new LlmResponse { Content = "From the tier.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } }, new LlmResponse { Content = "From the tier.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } }) { ModelNameOverride = "tier-model" },
            [vRoutedModelId] = new FakeLlmProvider(new LlmResponse { Content = "From the router.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } }) { ModelNameOverride = "routed-model" },
        });
        var vRouter = new FakeAutoRouter(new ConnectedModel(vRoutedModelId, 0, "Routed Provider", "Fake", "http://localhost", null, "routed-model"));
        var vSut = new AgentActions(objDb, new AgentSessionRegistry(), objGuards, vFactory, objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), new RoutingActions(objDb), vRouter);

        async Task<string?> AnswerAsync(int? aModelId)
        {
            var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);
            var vChunks = new List<AgentReplyChunk>();
            await foreach (var vChunk in vSut.SendAsync(vSessionId, "Hi", null, aModelId, SessionMode.GoAhead))
            {
                vChunks.Add(vChunk);
            }

            return vChunks[^1].ModelName;
        }

        Assert.Equal("routed-model", await AnswerAsync(null));
        Assert.Equal("tier-model", await AnswerAsync(vTierModelId));
        Assert.Equal(1, vRouter.Calls);

        vRouter.Pick = null;
        Assert.Equal("tier-model", await AnswerAsync(null));
        Assert.Equal(2, vRouter.Calls);
    }

    /// <summary>
    /// REQ-UI-111: when Automatic routing picks the model, then the router's reason is on the final piece and is stored
    /// with the reply, so it is still there when the session is read again; and when the owner picks the model there is
    /// no reason, because nothing was routed.
    /// </summary>
    [Fact]
    public async Task ReplyKeepsTheRoutersReasonWithItsModel()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-reason");
        var vRoleId = GetRoleId("flow-master");
        var vModelId = InsertConnectedModel(3, "small-model", "Small Provider");
        var vFactory = new RoutingFakeLlmProviderFactory(new Dictionary<int, ILlmProvider>
        {
            [vModelId] = new FakeLlmProvider(
                new LlmResponse { Content = "First answer.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } },
                new LlmResponse { Content = "Second answer.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } }) { ModelNameOverride = "small-model" },
        });
        var vRouter = new FakeAutoRouter(new ConnectedModel(vModelId, 0, "Small Provider", "Fake", "http://localhost", null, "small-model")) { Reason = "Automatic: short question, small model" };
        var vSut = new AgentActions(objDb, new AgentSessionRegistry(), objGuards, vFactory, objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), new RoutingActions(objDb), vRouter);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);

        var vRouted = new List<AgentReplyChunk>();
        await foreach (var vChunk in vSut.SendAsync(vSessionId, "Hi", null, null, SessionMode.GoAhead))
        {
            vRouted.Add(vChunk);
        }

        var vPicked = new List<AgentReplyChunk>();
        await foreach (var vChunk in vSut.SendAsync(vSessionId, "Hi again", null, vModelId, SessionMode.GoAhead))
        {
            vPicked.Add(vChunk);
        }

        Assert.Equal("Automatic: short question, small model", vRouted[^1].RoutingReason);
        Assert.Null(vPicked[^1].RoutingReason);
        var vReplies = (await vSut.ContinueSessionAsync(vSessionId)).Events.Where(aEvent => aEvent.Kind == "assistant").ToList();
        Assert.Equal(2, vReplies.Count);
        Assert.Equal("small-model", vReplies[0].Model);
        Assert.Equal("Automatic: short question, small model", vReplies[0].RoutingReason);
        Assert.Equal("small-model", vReplies[1].Model);
        Assert.Null(vReplies[1].RoutingReason);
    }

    /// <summary>
    /// REQ-UI-111: when the model service does not name the model that answered, then the reply still names it, by the
    /// identifier it was asked for, so no reply is shown without a model.
    /// </summary>
    [Fact]
    public async Task ReplyAlwaysNamesTheModelThatAnswered()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-unnamed");
        var vRoleId = GetRoleId("flow-master");
        InsertConnectedModel(1, "asked-for-model");
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);
        var vProvider = new FakeLlmProvider(new LlmResponse { Content = "Hello.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } }) { ModelNameOverride = string.Empty };
        var vSut = CreateSut(vProvider);

        var vChunks = new List<AgentReplyChunk>();
        await foreach (var vChunk in vSut.SendAsync(vSessionId, "Hi", null, null, SessionMode.GoAhead))
        {
            vChunks.Add(vChunk);
        }

        Assert.Equal("asked-for-model", vChunks[^1].ModelName);
        var vReply = (await vSut.ContinueSessionAsync(vSessionId)).Events.Single(aEvent => aEvent.Kind == "assistant");
        Assert.Equal("asked-for-model", vReply.Model);
    }

    /// <summary>
    /// REQ-FN-308: when an agent answers, then the system prompt the model receives is the agent's persona file and its
    /// commands, not only the one line of wording the role stores — the reason the analyst said nothing of its purpose
    /// or its commands.
    /// </summary>
    [Fact]
    public async Task ThePersonaFileReachesTheModelAsTheSystemPrompt()
    {
        var vFolder = Path.Combine(Chatur.Tests.Support.TestScratch.Root, $"chatur-persona-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(Path.Combine(vFolder, ".tfcore", "agents"));
            await File.WriteAllTextAsync(
                Path.Combine(vFolder, ".tfcore", "agents", "analyst.md"),
                "# analyst\n\n```yaml\nagent:\n  name: Chanakya\n  title: Business Analyst\n  whenToUse: Use for project briefs\ncommands:\n  - help: Show the commands\n  - create-project-brief {App}: Writes the brief\n```\n");
            var vProjectId = InsertProject(vFolder);
            var vRoleId = GetRoleId("analyst");
            InsertConnectedModel(1);
            var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.AskFirst);
            var vProvider = new FakeLlmProvider(new LlmResponse { Content = "Hello.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } });
            var vSut = new AgentActions(objDb, new AgentSessionRegistry(), objGuards, new FakeLlmProviderFactory(vProvider), objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), new RoutingActions(objDb), null, new Chatur.Core.Roles.AgentPersonaActions(objDb));

            await foreach (var _ in vSut.SendAsync(vSessionId, "What commands do you have?", null, null, SessionMode.AskFirst))
            {
            }

            var vSystem = vProvider.Seen.Single()[0];
            Assert.Contains("Chanakya", vSystem);
            Assert.Contains("*create-project-brief {App}", vSystem);
            Assert.Contains("Writes the brief", vSystem);
        }
        finally
        {
            Directory.Delete(vFolder, true);
        }
    }

    /// <summary>
    /// When a model call made for an unattended run is rate-limited and no model in the chain can take it, then the
    /// call raises the usage limit with the provider's retry-after for the run to wait out; the same limit shown to an
    /// owner is a note in the reply, not an exception (REQ-FN-064).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-064 a usage limit on a model call made for a run is raised with the provider's retry-after")]
    public async Task UsageLimitOnARunsModelCallIsRaisedWithRetryAfter()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-limit");
        var vRoleId = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vRouting = new RoutingActions(objDb);
        var vLimit = new LlmRateLimitException("Usage limit reached", HttpStatusCode.TooManyRequests, TimeSpan.FromMinutes(7));
        AgentActions NewSut() => new(objDb, new AgentSessionRegistry(), objGuards, new FakeLlmProviderFactory(new FakeLlmProvider(vLimit)), objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), vRouting);

        var vForRunSession = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);
        Chatur.Core.ProcessRuns.ModelUsageLimitException? vRaised = null;
        using (Chatur.Core.ProcessRuns.ModelCallScope.ForRun())
        {
            try
            {
                await foreach (var vChunk in NewSut().SendAsync(vForRunSession, "Hi", null, null, SessionMode.GoAhead))
                {
                    Assert.NotNull(vChunk);
                }
            }
            catch (Chatur.Core.ProcessRuns.ModelUsageLimitException vException)
            {
                vRaised = vException;
            }
        }

        var vOwnerSession = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);
        var vShown = new List<AgentReplyChunk>();
        await foreach (var vChunk in NewSut().SendAsync(vOwnerSession, "Hi", null, null, SessionMode.GoAhead))
        {
            vShown.Add(vChunk);
        }

        Assert.NotNull(vRaised);
        Assert.Equal(TimeSpan.FromMinutes(7), vRaised!.RetryAfter);
        Assert.Contains("Usage limit reached", vRaised.Message, StringComparison.Ordinal);
        Assert.False(Chatur.Core.ProcessRuns.ModelCallScope.IsForRun);
        Assert.Contains("Usage limit reached", string.Concat(vShown.Select(aChunk => aChunk.TextDelta)), StringComparison.Ordinal);
    }

    /// <summary>A rate limit TechieRag raises, a bare 429 and a wrapped one are usage limits; anything else is not (REQ-FN-064).</summary>
    [Fact(DisplayName = "REQ-FN-064 a rate limit from a provider is recognised as a usage limit and anything else is not")]
    public void RateLimitsAreRecognisedAsUsageLimits()
    {
        var vRate = Chatur.Core.ProcessRuns.ModelUsageLimit.Recognise(new LlmRateLimitException("slow down", HttpStatusCode.ServiceUnavailable, TimeSpan.FromSeconds(30)));
        var vBare = Chatur.Core.ProcessRuns.ModelUsageLimit.Recognise(new HttpRequestException("too many", null, HttpStatusCode.TooManyRequests));
        var vWrapped = Chatur.Core.ProcessRuns.ModelUsageLimit.Recognise(new InvalidOperationException("outer", new LlmRateLimitException("inner", HttpStatusCode.TooManyRequests, null)));

        Assert.Equal(TimeSpan.FromSeconds(30), vRate!.RetryAfter);
        Assert.Null(vBare!.RetryAfter);
        Assert.Equal("inner", vWrapped!.Message);
        Assert.Null(Chatur.Core.ProcessRuns.ModelUsageLimit.Recognise(new HttpRequestException("down", null, HttpStatusCode.InternalServerError)));
        Assert.Null(Chatur.Core.ProcessRuns.ModelUsageLimit.Recognise(new InvalidOperationException("no")));
    }

    /// <summary>
    /// When the project's build fails, for the same session, the set number of times in a row right
    /// after an approved change — the honest reading of "the same fix failing" this fix chose (see
    /// this row's checklist Remark) — then the second failure reaches the threshold and
    /// <see cref="AgentActions"/> actually climbs <c>"write-code"</c> to the next stronger tier and records why
    /// (REQ-FN-022), rather than the first failure alone (below the threshold) doing anything.
    /// </summary>
    [Fact(DisplayName = "REQ-FN-022 repeated failed builds after an approved change climb the work kind a tier and record why")]
    public async Task RunBuildEscalatesTheWorkKindAfterRepeatedFailedBuildsFollowingAnApprovedChange()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-k");
        var vRoleId = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);
        InsertApprovedChange(vSessionId);

        var vRouting = new RoutingActions(objDb);
        await vRouting.SetEscalationThresholdAsync(2);
        await vRouting.SetRoleTierAsync(vRoleId, 2); // a tier with a stronger one above it

        objProcessLauncher.ExitCode = 1; // every build in this test fails

        ToolCall NewBuildCall() => new() { Id = "call-build", Name = AgentToolNames.RunBuild, ArgumentsJson = "{}" };
        LlmResponse NewToolResponse() => new() { ToolCalls = [NewBuildCall()], Usage = new TokenUsage() };
        LlmResponse NewFinalResponse() => new() { Content = "Still failing.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } };

        // First failed build: one failure, below the threshold of 2 — no escalation yet.
        var vSut1 = new AgentActions(objDb, new AgentSessionRegistry(), objGuards, new FakeLlmProviderFactory(new FakeLlmProvider(NewToolResponse(), NewFinalResponse())), objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), vRouting);
        await foreach (var _ in vSut1.SendAsync(vSessionId, "Please rebuild.", null, null, SessionMode.GoAhead))
        {
        }

        Assert.Empty(ReadRoutingEscalations());

        // Second failed build reaches the threshold and climbs the tier.
        var vSut2 = new AgentActions(objDb, new AgentSessionRegistry(), objGuards, new FakeLlmProviderFactory(new FakeLlmProvider(NewToolResponse(), NewFinalResponse())), objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), vRouting);
        await foreach (var _ in vSut2.SendAsync(vSessionId, "Please rebuild again.", null, null, SessionMode.GoAhead))
        {
        }

        var vEscalation = Assert.Single(ReadRoutingEscalations());
        Assert.Equal("write-code", vEscalation.WorkKind);
        Assert.Equal(2, vEscalation.FromTier);
        Assert.Equal(1, vEscalation.ToTier);

        var vTiers = await vRouting.WorkTiersAsync();
        Assert.Equal(1, vTiers["write-code"]);
    }

    /// <summary>
    /// When the same repeated build failure is fixed (a later build succeeds), then the failure streak
    /// resets — a build that finally works must not silently count towards a future escalation
    /// (REQ-FN-022).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-022 a build that succeeds resets the failure streak")]
    public async Task RunBuildResetsTheFailureStreakOnceTheBuildSucceeds()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-l");
        var vRoleId = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);
        InsertApprovedChange(vSessionId);

        var vRouting = new RoutingActions(objDb);
        await vRouting.SetEscalationThresholdAsync(2);

        ToolCall NewBuildCall() => new() { Id = "call-build", Name = AgentToolNames.RunBuild, ArgumentsJson = "{}" };

        objProcessLauncher.ExitCode = 1;
        var vSutFail = new AgentActions(objDb, new AgentSessionRegistry(), objGuards, new FakeLlmProviderFactory(new FakeLlmProvider(
            new LlmResponse { ToolCalls = [NewBuildCall()], Usage = new TokenUsage() },
            new LlmResponse { Content = "Failed.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } })), objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), vRouting);
        await foreach (var _ in vSutFail.SendAsync(vSessionId, "Rebuild.", null, null, SessionMode.GoAhead))
        {
        }

        objProcessLauncher.ExitCode = 0; // the fix lands
        var vSutSucceed = new AgentActions(objDb, new AgentSessionRegistry(), objGuards, new FakeLlmProviderFactory(new FakeLlmProvider(
            new LlmResponse { ToolCalls = [NewBuildCall()], Usage = new TokenUsage() },
            new LlmResponse { Content = "Fixed.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } })), objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), vRouting);
        await foreach (var _ in vSutSucceed.SendAsync(vSessionId, "Rebuild again.", null, null, SessionMode.GoAhead))
        {
        }

        // A third failure alone must not escalate — the streak reset when the build succeeded.
        objProcessLauncher.ExitCode = 1;
        var vSutFailAgain = new AgentActions(objDb, new AgentSessionRegistry(), objGuards, new FakeLlmProviderFactory(new FakeLlmProvider(
            new LlmResponse { ToolCalls = [NewBuildCall()], Usage = new TokenUsage() },
            new LlmResponse { Content = "Failed again.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } })), objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), vRouting);
        await foreach (var _ in vSutFailAgain.SendAsync(vSessionId, "Rebuild once more.", null, null, SessionMode.GoAhead))
        {
        }

        Assert.Empty(ReadRoutingEscalations());
    }

    private void InsertApprovedChange(int aSessionId)
    {
        using var vConnection = objDb.OpenConnection();
        vConnection.Execute(
            "INSERT INTO Change (SessionId, FilePath, Before, After, Status) VALUES (@aSessionId, 'a.cs', 'old', 'new', 'Approved');",
            new { aSessionId });
    }

    // Dapper's constructor-based materialization needs an exact type match against SQLite's own
    // INTEGER width (Int64) — the same reason every Dapper row record in AgentActions.cs itself takes
    // `long` and narrows to `int` afterwards.
    private sealed record RoutingEscalationRawRow(string WorkKind, long FromTier, long ToTier, string Reason);

    private sealed record RoutingEscalationRow(string WorkKind, int FromTier, int ToTier, string Reason);

    private IReadOnlyList<RoutingEscalationRow> ReadRoutingEscalations()
    {
        using var vConnection = objDb.OpenConnection();
        return vConnection.Query<RoutingEscalationRawRow>("SELECT WorkKind, FromTier, ToTier, Reason FROM RoutingEscalation;")
            .Select(r => new RoutingEscalationRow(r.WorkKind, (int)r.FromTier, (int)r.ToTier, r.Reason))
            .ToList();
    }

    /// <summary>
    /// When the model is still writing, then the first text delta reaches the caller before the model
    /// has finished — proven by holding the fake model open after its first delta until the caller has
    /// read that delta — and the whole reply and its token count still arrive intact (REQ-FN-027,
    /// REQ-FN-026).
    /// </summary>
    [Fact]
    public async Task SendAsyncYieldsEachDeltaAsItArrives()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-m");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, GetRoleId("flow-master"), SessionMode.GoAhead);

        var vGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var vProvider = new FakeLlmProvider(
            new LlmResponse { Content = "abcdef", Usage = new TokenUsage { InputTokens = 3, OutputTokens = 4 } })
        {
            GateAfterFirstDelta = vGate
        };
        var vSut = CreateSut(vProvider);

        var vChunks = new List<AgentReplyChunk>();
        await foreach (var vChunk in vSut.SendAsync(vSessionId, "Hi", null, null, SessionMode.GoAhead))
        {
            vChunks.Add(vChunk);
            if (vChunks.Count == 1)
            {
                Assert.Equal("abc", vChunk.TextDelta);
                Assert.False(vChunk.IsFinal);
                vGate.SetResult(); // only now may the model finish
            }
        }

        Assert.Equal("abcdef", string.Concat(vChunks.Select(c => c.TextDelta)));
        Assert.True(vChunks[^1].IsFinal);
        Assert.Equal(7, vChunks[^1].TokensUsed);
    }

    /// <summary>
    /// When a turn uses a tool and then answers, then the tool call still passes the guards and runs,
    /// the text of both model turns is shown in order, and the token count and model name come from the
    /// completed events of the whole reply (REQ-FN-027, REQ-FN-026, REQ-FN-036).
    /// </summary>
    [Fact]
    public async Task SendAsyncStreamsTheTextOfEveryTurnAroundAToolCall()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-n");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, GetRoleId("flow-master"), SessionMode.GoAhead);

        var vProvider = new FakeLlmProvider(
            new LlmResponse
            {
                Content = "Editing now.",
                ToolCalls = [new ToolCall { Id = "call-1", Name = AgentToolNames.EditFile, ArgumentsJson = """{"path":"n.txt","content":"n"}""" }],
                Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 }
            },
            new LlmResponse { Content = "Done.", Usage = new TokenUsage { InputTokens = 2, OutputTokens = 2 } });
        var vSut = CreateSut(vProvider);

        var vChunks = new List<AgentReplyChunk>();
        await foreach (var vChunk in vSut.SendAsync(vSessionId, "Edit n.txt", null, null, SessionMode.GoAhead))
        {
            vChunks.Add(vChunk);
        }

        Assert.Equal("Editing now.\n\nDone.", string.Concat(vChunks.Select(c => c.TextDelta)));
        Assert.Equal(6, vChunks[^1].TokensUsed);
        Assert.Equal("fake-model", vChunks[^1].ModelName);
        Assert.Contains(objFiles.Saved, s => s.Path == "n.txt");
    }

    /// <summary>
    /// When a model fails after it has already shown text, then the call is not replayed on the next
    /// model in the chain — the failure is reported after the text already shown, and the reply names
    /// no model (REQ-FN-021, REQ-FN-027).
    /// </summary>
    [Fact]
    public async Task SendAsyncDoesNotReplayOnAnotherModelOnceTextHasBeenShown()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-o");
        var vFirstModelId = InsertConnectedModel(2, "model-first", "First Provider");
        var vSecondModelId = InsertConnectedModel(2, "model-second", "Second Provider");
        var vRouting = new RoutingActions(objDb);
        await vRouting.ReorderChainAsync(2, [vFirstModelId, vSecondModelId]);
        var vSessionId = InsertSession(vProjectId, GetRoleId("flow-master"), SessionMode.GoAhead);

        var vFirst = new FakeLlmProvider(new LlmResponse { Content = "abcdef", Usage = new TokenUsage() })
        {
            FailAfterFirstDelta = new HttpRequestException("Overloaded.", null, HttpStatusCode.ServiceUnavailable)
        };
        var vSecond = new FakeLlmProvider(new LlmResponse { Content = "never shown", Usage = new TokenUsage() });
        var vFactory = new RoutingFakeLlmProviderFactory(new Dictionary<int, ILlmProvider>
        {
            [vFirstModelId] = vFirst,
            [vSecondModelId] = vSecond,
        });
        var vSut = new AgentActions(objDb, new AgentSessionRegistry(), objGuards, vFactory, objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), vRouting);

        var vChunks = new List<AgentReplyChunk>();
        await foreach (var vChunk in vSut.SendAsync(vSessionId, "Hi", null, vFirstModelId, SessionMode.GoAhead))
        {
            vChunks.Add(vChunk);
        }

        var vText = string.Concat(vChunks.Select(c => c.TextDelta));
        Assert.StartsWith("abc", vText);
        Assert.Contains("First Provider did not answer: Overloaded.", vText);
        Assert.DoesNotContain("never shown", vText);
        Assert.Equal(0, vSecond.StreamCount);
        Assert.Null(vChunks[^1].ModelName);
    }

    /// <summary>
    /// When the owner stops a session while the model is mid-stream, then the send ends without a final
    /// chunk, the model's wait is cancelled, and the text shown so far stays on record (REQ-UI-023,
    /// REQ-FN-027).
    /// </summary>
    [Fact]
    public async Task SendAsyncStopsMidStreamWhenTheSessionIsStopped()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-p");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, GetRoleId("flow-master"), SessionMode.GoAhead);

        var vProvider = new FakeLlmProvider(new LlmResponse { Content = "abcdef", Usage = new TokenUsage() })
        {
            GateAfterFirstDelta = new TaskCompletionSource() // never released: only a stop ends the wait
        };
        var vRegistry = new AgentSessionRegistry();
        var vSut = new AgentActions(objDb, vRegistry, objGuards, new FakeLlmProviderFactory(vProvider), objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), new RoutingActions(objDb));

        var vChunks = new List<AgentReplyChunk>();
        await foreach (var vChunk in vSut.SendAsync(vSessionId, "Hi", null, null, SessionMode.GoAhead))
        {
            vChunks.Add(vChunk);
            vRegistry.Cancel(vSessionId);
        }

        var vOnly = Assert.Single(vChunks);
        Assert.Equal("abc", vOnly.TextDelta);
        Assert.DoesNotContain(vChunks, c => c.IsFinal);

        using var vConnection = objDb.OpenConnection();
        var vRecorded = vConnection.QuerySingleOrDefault<string>(
            "SELECT Payload FROM SessionEvent WHERE SessionId = @vSessionId AND Kind = 'assistant';", new { vSessionId });
        Assert.Equal("abc", vRecorded);
    }

    /// <summary>
    /// When the owner stops a session, then the session is marked Stopped and exactly one "stopped"
    /// step is recorded after the earlier events for the activity panel to show (REQ-UI-023).
    /// </summary>
    [Fact]
    public async Task StopAsyncRecordsAStoppedActivityStep()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-stop");
        var vSessionId = InsertSession(vProjectId, GetRoleId("flow-master"), SessionMode.GoAhead);
        var vSut = CreateSut(new FakeLlmProvider());

        await vSut.StopAsync(vSessionId);

        using var vConnection = objDb.OpenConnection();
        var vState = vConnection.QuerySingle<string>("SELECT State FROM Session WHERE SessionId = @vSessionId;", new { vSessionId });
        Assert.Equal("Stopped", vState);

        var vStopped = vConnection.Query<string>(
            "SELECT Payload FROM SessionEvent WHERE SessionId = @vSessionId AND Kind = 'stopped';", new { vSessionId }).ToList();
        Assert.Equal("Stopped by the owner.", Assert.Single(vStopped));
    }

    /// <summary>When no provider is connected, then the reply says so in one piece rather than failing outright (graceful degradation; "needs a provider key (owner)").</summary>
    [Fact]
    public async Task SendAsyncSaysNoProviderIsConfiguredWhenNoneAreConnected()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-f");
        var vRoleId = GetRoleId("architect");
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);

        var vSut = CreateSut(new FakeLlmProvider());

        var vChunks = new List<AgentReplyChunk>();
        await foreach (var vReplyChunk in vSut.SendAsync(vSessionId, "Hello", null, null, SessionMode.GoAhead))
        {
            vChunks.Add(vReplyChunk);
        }

        var vOnlyChunk = Assert.Single(vChunks);
        Assert.Contains("No model provider is configured", vOnlyChunk.TextDelta);
        Assert.True(vOnlyChunk.IsFinal);
    }

    /// <summary>When a project has never had a session, then the Analyst is suggested, with a reason (REQ-FN-024).</summary>
    [Fact]
    public async Task SuggestAgentAsyncSuggestsTheAnalystWhenNoSessionExists()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-g");
        var vSut = CreateSut(new FakeLlmProvider());

        var vSuggestion = await vSut.SuggestAgentAsync(vProjectId);

        Assert.Equal(GetRoleId("analyst"), vSuggestion.RoleId);
        Assert.Contains("analyst", vSuggestion.Why, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>When the last session left nothing waiting, then that same role is suggested again, with a reason naming it (REQ-FN-024).</summary>
    [Fact]
    public async Task SuggestAgentAsyncContinuesTheLastRoleWhenNothingIsWaiting()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-h");
        var vRoleId = GetRoleId("architect");
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);
        InsertUserMessage(vSessionId, "Draw the architecture.");

        var vSut = CreateSut(new FakeLlmProvider());
        var vSuggestion = await vSut.SuggestAgentAsync(vProjectId);

        Assert.Equal(vRoleId, vSuggestion.RoleId);
        Assert.Equal("Continuing after Architect's last session on this project.", vSuggestion.Why);
    }

    /// <summary>
    /// When a brand-new account opens a project, the Workbench opens an empty conversation for it on its own
    /// (REQ-FN-008); then the line beside the picker does not say "Continuing after Analyst's last session", because
    /// nothing was said in any earlier session, and the Analyst is still the one suggested (REQ-FN-024, 29 Nov 2026
    /// screen walk).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-024 an empty conversation is not an earlier session to continue after")]
    public async Task EmptySessionIsNotContinued()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-empty-session");
        var vSut = CreateSut(new FakeLlmProvider());
        await vSut.EnsureActiveSessionAsync(vProjectId);

        var vSuggestion = await vSut.SuggestAgentAsync(vProjectId);

        Assert.Equal(GetRoleId("analyst"), vSuggestion.RoleId);
        Assert.DoesNotContain("Continuing after", vSuggestion.Why);
        Assert.Equal("Nothing has been said on this project yet; Analyst begins.", vSuggestion.Why);
    }

    /// <summary>
    /// When the owner starts a new conversation, then it is the newest session with the chosen role,
    /// it holds none of the earlier conversation, and the earlier one is still in the history
    /// (REQ-UI-031, mockups/main.html <c>new-chat</c>).
    /// </summary>
    [Fact(DisplayName = "REQ-UI-031 a new conversation keeps the earlier one in the history")]
    public async Task StartSessionAsyncKeepsTheEarlierOneInTheHistory()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-new-chat");
        var vAnalyst = GetRoleId("analyst");
        var vFlowMaster = GetRoleId("flow-master");
        var vSut = CreateSut(new FakeLlmProvider(new LlmResponse { Content = "Hi.", Usage = new TokenUsage() }));
        var vFirst = await vSut.EnsureActiveSessionAsync(vProjectId);

        var vNew = await vSut.StartSessionAsync(vProjectId, vFlowMaster);

        Assert.NotEqual(vFirst.SessionId, vNew.SessionId);
        Assert.Equal("Flow master", vNew.RoleName, ignoreCase: true);
        Assert.Empty((await vSut.ContinueSessionAsync(vNew.SessionId)).Events);
        var vSessions = await vSut.SessionsAsync(vProjectId);
        Assert.Equal(2, vSessions.Count);
        Assert.Contains(vSessions, s => s.SessionId == vFirst.SessionId);
        Assert.NotEqual(vAnalyst, vFlowMaster);
    }

    /// <summary>
    /// When a project's newest session is one a process step started for its agent, then the owner's conversation
    /// opens on the owner's own newest session, the step's session is not in the owner's history, and the
    /// suggestion does not name the step's agent (REQ-FN-084; the panel follows the step only from Process run, REQ-UI-071).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-084 a session a step started is never the owner's conversation")]
    public async Task StepSessionIsNeverTheOwnersConversation()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-step-session");
        var vAnalyst = GetRoleId("analyst");
        var vVerifier = GetRoleId("verifier");
        var vSut = CreateSut(new FakeLlmProvider(new LlmResponse { Content = "Hi.", Usage = new TokenUsage() }));
        var vOwners = InsertSession(vProjectId, vAnalyst, SessionMode.AskFirst);
        await Task.Delay(20);
        var vStep = InsertSession(vProjectId, vVerifier, SessionMode.GoAhead);
        InsertStepWork(vProjectId, vStep);

        var vOpened = await vSut.EnsureActiveSessionAsync(vProjectId);
        var vSessions = await vSut.SessionsAsync(vProjectId);
        var vSuggestion = await vSut.SuggestAgentAsync(vProjectId);

        Assert.Equal(vOwners, vOpened.SessionId);
        Assert.Equal(vOwners, Assert.Single(vSessions).SessionId);
        Assert.Equal(vAnalyst, vSuggestion.RoleId);
    }

    /// <summary>
    /// When a project has only a session a process step started, then the owner gets a conversation of their own
    /// rather than the step's (REQ-FN-084).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-084 a project with only a step session still gets the owner a conversation of their own")]
    public async Task OnlyAStepSessionStartsTheOwnersOwn()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-step-only");
        var vVerifier = GetRoleId("verifier");
        var vSut = CreateSut(new FakeLlmProvider(new LlmResponse { Content = "Hi.", Usage = new TokenUsage() }));
        var vStep = InsertSession(vProjectId, vVerifier, SessionMode.GoAhead);
        InsertStepWork(vProjectId, vStep);

        var vOpened = await vSut.EnsureActiveSessionAsync(vProjectId);

        Assert.NotEqual(vStep, vOpened.SessionId);
    }

    /// <summary>
    /// When a session is continued, then its own summary and every event it recorded come back in
    /// order — the same record <see cref="AgentActions.SendAsync"/> wrote as the turn ran, so a
    /// restart shows exactly what happened (REQ-FN-031, REQ-FN-032).
    /// </summary>
    [Fact]
    public async Task ContinueSessionAsyncReturnsEveryRecordedEventInOrder()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-i");
        var vRoleId = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);

        var vSut = CreateSut(new FakeLlmProvider(new LlmResponse { Content = "Hi.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } }));
        await foreach (var _ in vSut.SendAsync(vSessionId, "Hello", null, null, SessionMode.GoAhead))
        {
        }

        var vDetail = await vSut.ContinueSessionAsync(vSessionId);

        Assert.Equal(vSessionId, vDetail.Summary.SessionId);
        Assert.Equal("Flow master", vDetail.Summary.RoleName);
        Assert.True(vDetail.Events.Count >= 2);
        Assert.Equal("user", vDetail.Events[0].Kind);
        Assert.Equal("Hello", vDetail.Events[0].Payload);
        Assert.Contains(vDetail.Events, e => e.Kind == "assistant" && e.Payload == "Hi.");
    }

    /// <summary>Deletes the temporary database file this test created.</summary>
    /// <summary>
    /// When the model calls <c>correct-wording</c> for a role, then the call passes the guards, the
    /// role's wording changes as a versioned save, <c>CorrectionActions.ListAsync</c> returns a row
    /// with the before and after wording, the reason and when (REQ-UI-034), and undoing that row puts
    /// the old wording back (REQ-FN-038).
    /// </summary>
    [Fact(DisplayName = "REQ-UI-034 an agent correction changes the role wording and logs a correction")]
    public async Task SendAsyncCorrectsARoleWordingAndLogsTheCorrection()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-correct");
        var vRoleId = GetRoleId("verifier");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.AskFirst);
        var vOldWording = ReadRoleWording("analyst");
        const string vNewWording = "Reads the project and the BRD, asks the owner when a requirement is unclear, and never changes code.";

        var vArguments = System.Text.Json.JsonSerializer.Serialize(new { kind = "role", target = "analyst", wording = vNewWording, reason = "It never said to ask when unsure." });
        var vProvider = new FakeLlmProvider(
            new LlmResponse { ToolCalls = [new ToolCall { Id = "call-c", Name = AgentToolNames.CorrectWording, ArgumentsJson = vArguments }], Usage = new TokenUsage() },
            new LlmResponse { Content = "Corrected.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } });
        var vSut = CreateSut(vProvider);

        var vBefore = DateTime.UtcNow.AddSeconds(-1);
        await foreach (var _ in vSut.SendAsync(vSessionId, "Fix the analyst wording.", null, null, SessionMode.AskFirst))
        {
        }

        Assert.Equal(vNewWording, ReadRoleWording("analyst"));
        var vCorrection = Assert.Single(await objCorrections.ListAsync());
        Assert.Equal("analyst", vCorrection.Target);
        Assert.Equal(vOldWording, vCorrection.Before);
        Assert.Equal(vNewWording, vCorrection.After);
        Assert.Equal("It never said to ask when unsure.", vCorrection.Why);
        Assert.Equal("Proposed", vCorrection.Status);
        Assert.True(vCorrection.CreatedUtc >= vBefore);
        Assert.Equal(0, CountSessionEvents(vSessionId, "refusal"));

        await objCorrections.UndoAsync(vCorrection.CorrectionId);

        Assert.Equal(vOldWording, ReadRoleWording("analyst"));
        Assert.Equal("Undone", Assert.Single(await objCorrections.ListAsync()).Status);
    }

    /// <summary>
    /// When the model calls <c>correct-wording</c> for a rule and for a process step, then each
    /// text changes, each gains a correction row, and undoing them puts the old text back (REQ-UI-034).
    /// </summary>
    [Fact(DisplayName = "REQ-UI-034 a rule and a step correction are logged and undo restores them")]
    public async Task SendAsyncCorrectsARuleAndAStepAndUndoRestoresThem()
    {
        var vProjectId = InsertProject("/tmp/chatur-tests/proj-correct-rule");
        var vRoleId = GetRoleId("flow-master");
        InsertConnectedModel(1);
        var vSessionId = InsertSession(vProjectId, vRoleId, SessionMode.GoAhead);
        int vRuleId;
        using (var vConnection = objDb.OpenConnection())
        {
            vRuleId = vConnection.ExecuteScalar<int>("SELECT MIN(RuleId) FROM Rule;");
            vConnection.Execute("INSERT INTO ProcessStepText (ProcessCode, StepCode, Text, Version) VALUES ('build-phase', 'smoke', 'Smoke it once.', 1);");
        }

        var vOldRule = ReadRuleText(vRuleId);
        var vRuleArguments = System.Text.Json.JsonSerializer.Serialize(new { kind = "rule", target = vRuleId.ToString(), wording = "A reworded rule.", reason = "It was ambiguous." });
        var vStepArguments = System.Text.Json.JsonSerializer.Serialize(new { kind = "step", target = "build-phase/smoke", wording = "Smoke it at two widths.", reason = "One width missed overlap." });
        var vProvider = new FakeLlmProvider(
            new LlmResponse
            {
                ToolCalls =
                [
                    new ToolCall { Id = "call-r", Name = AgentToolNames.CorrectWording, ArgumentsJson = vRuleArguments },
                    new ToolCall { Id = "call-s", Name = AgentToolNames.CorrectWording, ArgumentsJson = vStepArguments }
                ],
                Usage = new TokenUsage()
            },
            new LlmResponse { Content = "Done.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } });

        await foreach (var _ in CreateSut(vProvider).SendAsync(vSessionId, "Fix the wording.", null, null, SessionMode.GoAhead))
        {
        }

        Assert.Equal("A reworded rule.", ReadRuleText(vRuleId));
        Assert.Equal("Smoke it at two widths.", ReadStepText("build-phase", "smoke"));
        var vCorrections = await objCorrections.ListAsync();
        Assert.Equal(2, vCorrections.Count);

        foreach (var vCorrection in vCorrections)
        {
            await objCorrections.UndoAsync(vCorrection.CorrectionId);
        }

        Assert.Equal(vOldRule, ReadRuleText(vRuleId));
        Assert.Equal("Smoke it once.", ReadStepText("build-phase", "smoke"));
    }

    /// <summary>
    /// When a session turn reaches a model in a project, then <c>sessions.jsonl</c> carries one line in TechieFlow's shape
    /// (numbers as numbers, <c>ts</c>, <c>harness</c> naming Chatur) with the session id, the model and what the session
    /// has used in all, and a figure not measured is null; no other file is made, and never an empty one
    /// (REQ-FN-040, REQ-FN-041, REQ-FN-042; owner's test of 25 Nov 2026).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-040 a session turn writes its record in TechieFlow's shape and no other file")]
    public async Task SendAsyncWritesASessionRecordIntoTheProjectMetrics()
    {
        var vFolder = Path.Combine(Chatur.Tests.Support.TestScratch.Root, $"chatur-metrics-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(vFolder, "docs", "metrics"));
        try
        {
            var vProjectId = InsertProject(vFolder);
            InsertConnectedModel(1);
            var vSessionId = InsertSession(vProjectId, GetRoleId("flow-master"), SessionMode.GoAhead);
            var vProvider = new FakeLlmProvider(
                new LlmResponse { Content = "Hello.", Usage = new TokenUsage { InputTokens = 10, OutputTokens = 5 } });

            await foreach (var _ in CreateSut(vProvider).SendAsync(vSessionId, "Hi", null, null, SessionMode.GoAhead))
            {
            }

            var vMetrics = Path.Combine(vFolder, "docs", "metrics");
            Assert.Equal(["sessions.jsonl"], new DirectoryInfo(vMetrics).GetFiles().Select(f => f.Name).ToArray());

            var vLine = Assert.Single(File.ReadAllLines(Path.Combine(vMetrics, "sessions.jsonl")));
            using var vDoc = System.Text.Json.JsonDocument.Parse(vLine);
            var vRoot = vDoc.RootElement;
            Assert.Equal(1, vRoot.GetProperty("v").GetInt32());
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$", vRoot.GetProperty("ts").GetString());
            Assert.Equal("chatur", vRoot.GetProperty("harness").GetString());
            Assert.Equal("session", vRoot.GetProperty("kind").GetString());
            Assert.EndsWith($"-{vSessionId}", vRoot.GetProperty("session_id").GetString());
            Assert.Equal("fake-model", vRoot.GetProperty("model").GetString());
            Assert.Equal(System.Text.Json.JsonValueKind.Number, vRoot.GetProperty("input_tokens").ValueKind);
            Assert.Equal(10, vRoot.GetProperty("input_tokens").GetInt64());
            Assert.Equal(5, vRoot.GetProperty("output_tokens").GetInt64());
            Assert.Equal(System.Text.Json.JsonValueKind.Null, vRoot.GetProperty("cost_usd").ValueKind);
        }
        finally
        {
            Directory.Delete(vFolder, true);
        }
    }

    /// <summary>
    /// The owner's case of 25 Nov 2026: a real chat with a model in a folder that has no <c>docs/metrics</c> yet. The
    /// folder is made and the session and its tokens are written, and a second turn updates the session's record to what
    /// the two turns used in all (TfLens keeps the record with the most output tokens).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-040 a session turn in a folder with no docs/metrics makes it and records the session")]
    public async Task SendAsyncMakesTheMetricsFolderForARealModelCall()
    {
        var vFolder = Path.Combine(Chatur.Tests.Support.TestScratch.Root, $"chatur-fresh-{Guid.NewGuid():N}");
        Directory.CreateDirectory(vFolder);
        try
        {
            var vProjectId = InsertProject(vFolder);
            InsertConnectedModel(1);
            var vSessionId = InsertSession(vProjectId, GetRoleId("flow-master"), SessionMode.GoAhead);
            var vProvider = new FakeLlmProvider(
                new LlmResponse { Content = "Hello.", Usage = new TokenUsage { InputTokens = 10, OutputTokens = 5 } },
                new LlmResponse { Content = "Again.", Usage = new TokenUsage { InputTokens = 20, OutputTokens = 7 } });
            var vSut = CreateSut(vProvider);

            await foreach (var _ in vSut.SendAsync(vSessionId, "Hi", null, null, SessionMode.GoAhead))
            {
            }

            await foreach (var _ in vSut.SendAsync(vSessionId, "And?", null, null, SessionMode.GoAhead))
            {
            }

            var vLines = File.ReadAllLines(Path.Combine(vFolder, "docs", "metrics", "sessions.jsonl"));
            Assert.Equal(2, vLines.Length);
            using var vLast = System.Text.Json.JsonDocument.Parse(vLines[^1]);
            Assert.Equal(30, vLast.RootElement.GetProperty("input_tokens").GetInt64());
            Assert.Equal(12, vLast.RootElement.GetProperty("output_tokens").GetInt64());
        }
        finally
        {
            Directory.Delete(vFolder, true);
        }
    }

    /// <summary>
    /// When no model provider is configured, then no model was called and nothing is recorded: the folder that was only
    /// opened holds nothing afterwards, not even <c>docs</c> (BRD-74: a folder only opened gets no file).
    /// </summary>
    [Fact(DisplayName = "REQ-FN-042 a turn that never reached a model leaves the opened folder untouched")]
    public async Task SendAsyncWithoutAModelWritesNothing()
    {
        var vFolder = Path.Combine(Chatur.Tests.Support.TestScratch.Root, $"chatur-untouched-{Guid.NewGuid():N}");
        Directory.CreateDirectory(vFolder);
        try
        {
            var vProjectId = InsertProject(vFolder);
            var vSessionId = InsertSession(vProjectId, GetRoleId("analyst"), SessionMode.AskFirst);

            await foreach (var _ in CreateSut(new FakeLlmProvider()).SendAsync(vSessionId, "Hi", null, null, SessionMode.AskFirst))
            {
            }

            Assert.Empty(Directory.GetFileSystemEntries(vFolder));
        }
        finally
        {
            Directory.Delete(vFolder, true);
        }
    }

    /// <summary>
    /// When the agent runs a build, then a <c>runs</c> record with the command and its result is written
    /// (REQ-FN-040), and a project whose metrics folder cannot be written never breaks the turn (REQ-UI-035).
    /// </summary>
    [Fact]
    public async Task SendAsyncWritesARunRecordForABuildAndSurvivesAnUnwritableMetricsFolder()
    {
        var vFolder = Path.Combine(Chatur.Tests.Support.TestScratch.Root, $"chatur-metrics-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(vFolder, "docs", "metrics"));
        try
        {
            var vProjectId = InsertProject(vFolder);
            InsertConnectedModel(1);
            var vSessionId = InsertSession(vProjectId, GetRoleId("flow-master"), SessionMode.GoAhead);
            objProcessLauncher.ExitCode = 0;
            var vProvider = new FakeLlmProvider(
                new LlmResponse { ToolCalls = [new ToolCall { Id = "call-b", Name = AgentToolNames.RunBuild, ArgumentsJson = "{}" }], Usage = new TokenUsage() },
                new LlmResponse { Content = "Built.", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 1 } });

            await foreach (var _ in CreateSut(vProvider).SendAsync(vSessionId, "Build it.", null, null, SessionMode.GoAhead))
            {
            }

            var vRun = Assert.Single(File.ReadAllLines(Path.Combine(vFolder, "docs", "metrics", "runs.jsonl")));
            Assert.Contains("\"cmd\":\"dotnet build\"", vRun);
            Assert.Contains("\"build_result\":\"pass\"", vRun);
            Assert.Contains("\"mode\":null", vRun);
        }
        finally
        {
            Directory.Delete(vFolder, true);
        }

        // A project folder that is a file (so docs/metrics cannot exist) must not break the turn.
        var vBlocker = Path.Combine(Chatur.Tests.Support.TestScratch.Root, $"chatur-blocker-{Guid.NewGuid():N}");
        await File.WriteAllTextAsync(vBlocker, "x");
        try
        {
            var vProjectId = InsertProject(vBlocker);
            var vSessionId = InsertSession(vProjectId, GetRoleId("analyst"), SessionMode.AskFirst);
            var vChunks = new List<AgentReplyChunk>();
            await foreach (var vChunk in CreateSut(new FakeLlmProvider()).SendAsync(vSessionId, "Hi", null, null, SessionMode.AskFirst))
            {
                vChunks.Add(vChunk);
            }

            Assert.True(vChunks[^1].IsFinal);
        }
        finally
        {
            File.Delete(vBlocker);
        }
    }

    private string ReadRoleWording(string aCode)
    {
        using var vConnection = objDb.OpenConnection();
        return vConnection.QuerySingle<string>("SELECT Wording FROM Role WHERE Code = @aCode;", new { aCode });
    }

    private string ReadRuleText(int aRuleId)
    {
        using var vConnection = objDb.OpenConnection();
        return vConnection.QuerySingle<string>("SELECT Text FROM Rule WHERE RuleId = @aRuleId;", new { aRuleId });
    }

    private string ReadStepText(string aProcessCode, string aStepCode)
    {
        using var vConnection = objDb.OpenConnection();
        return vConnection.QuerySingle<string>("SELECT Text FROM ProcessStepText WHERE ProcessCode = @aProcessCode AND StepCode = @aStepCode;", new { aProcessCode, aStepCode });
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(objDatabasePath))
        {
            File.Delete(objDatabasePath);
        }
    }

    private AgentActions CreateSut(FakeLlmProvider aProvider) =>
        new(objDb, new AgentSessionRegistry(), objGuards, new FakeLlmProviderFactory(aProvider), objFiles, objProcessLauncher, objCorrections, objMeasurements, new SystemClock(), new RoutingActions(objDb));

    private int InsertProject(string aPath)
    {
        using var vConnection = objDb.OpenConnection();
        var vId = vConnection.ExecuteScalar<long>(
            "INSERT INTO Project (Name, Path, Kind) VALUES (@Name, @aPath, 'Folder'); SELECT last_insert_rowid();",
            new { Name = Path.GetFileName(aPath), aPath });
        return (int)vId;
    }

    private void InsertStepWork(int aProjectId, int aSessionId)
    {
        using var vConnection = objDb.OpenConnection();
        var vRunId = vConnection.ExecuteScalar<long>(
            "INSERT INTO ProcessRun (ProjectId, ProcessCode, State, CurrentStep, StartedUtc) VALUES (@aProjectId, 'verify-phase', 'running', 4, @vNow); SELECT last_insert_rowid();",
            new { aProjectId, vNow = DateTime.UtcNow.ToString("O") });
        vConnection.Execute(
            "INSERT INTO ProcessRunStepWork (RunId, Position, SessionId, AgentName, Tier, State, Task, StartedUtc) VALUES (@vRunId, 4, @aSessionId, 'Verifier', 1, 'working', 'task', @vNow);",
            new { vRunId, aSessionId, vNow = DateTime.UtcNow.ToString("O") });
    }

    private int InsertSession(int aProjectId, int aRoleId, SessionMode aMode)
    {
        using var vConnection = objDb.OpenConnection();
        var vId = vConnection.ExecuteScalar<long>(
            "INSERT INTO Session (ProjectId, RoleId, Mode, State, StartedUtc) VALUES (@aProjectId, @aRoleId, @vMode, 'Active', @vStartedUtc); SELECT last_insert_rowid();",
            new { aProjectId, aRoleId, vMode = aMode.ToString(), vStartedUtc = DateTime.UtcNow.ToString("O") });
        return (int)vId;
    }

    private void InsertUserMessage(int aSessionId, string aText)
    {
        using var vConnection = objDb.OpenConnection();
        vConnection.Execute(
            "INSERT INTO SessionEvent (SessionId, Seq, Kind, Payload, CreatedUtc) VALUES (@aSessionId, 1, 'user', @aText, @vNow);",
            new { aSessionId, aText, vNow = DateTime.UtcNow.ToString("O") });
    }

    private int InsertConnectedModel(int aTier, string aIdentifier = "fake-identifier", string aProviderName = "Test Provider")
    {
        using var vConnection = objDb.OpenConnection();
        var vProviderId = vConnection.ExecuteScalar<long>(
            "INSERT INTO Provider (Name, Connector, SignInMethod, BaseUrl, SecretName, State) VALUES (@aProviderName, 'Fake', 'Key', 'http://localhost', NULL, 'Connected'); SELECT last_insert_rowid();",
            new { aProviderName });
        var vModelId = vConnection.ExecuteScalar<long>(
            "INSERT INTO Model (ProviderId, Tier, Identifier) VALUES (@vProviderId, @aTier, @aIdentifier); SELECT last_insert_rowid();",
            new { vProviderId, aTier, aIdentifier });
        return (int)vModelId;
    }

    private int GetRoleId(string aCode)
    {
        using var vConnection = objDb.OpenConnection();
        return vConnection.QuerySingleOrDefault<int?>("SELECT RoleId FROM Role WHERE Code = @aCode;", new { aCode })
            ?? throw new InvalidOperationException($"Role \"{aCode}\" was not seeded.");
    }

    private string? ReadChangeStatus(int aSessionId)
    {
        using var vConnection = objDb.OpenConnection();
        return vConnection.QuerySingleOrDefault<string>("SELECT Status FROM Change WHERE SessionId = @aSessionId;", new { aSessionId });
    }

    private long CountSessionEvents(int aSessionId, string aKind)
    {
        using var vConnection = objDb.OpenConnection();
        return vConnection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM SessionEvent WHERE SessionId = @aSessionId AND Kind = @aKind;", new { aSessionId, aKind });
    }

    private sealed class TestDbConnectionFactory : IDbConnectionFactory
    {
        private readonly string objConnectionString;

        public TestDbConnectionFactory(string aConnectionString) => objConnectionString = aConnectionString;

        public IDbConnection OpenConnection()
        {
            var vConnection = new SqliteConnection(objConnectionString);
            vConnection.Open();
            using var vPragma = vConnection.CreateCommand();
            vPragma.CommandText = "PRAGMA foreign_keys = ON;";
            vPragma.ExecuteNonQuery();
            return vConnection;
        }
    }

    private sealed class FakeFileActions : IFileActions
    {
        private readonly Dictionary<(int ProjectId, string Path), string> objFiles = new();

        public List<(int ProjectId, string Path, string Content)> Saved { get; } = [];

        public Task<IReadOnlyList<FileTreeNode>> TreeAsync(int aProjectId, CancellationToken aCt = default) =>
            throw new NotSupportedException("Not used by AgentActions.");

        public Task<string> ReadAsync(int aProjectId, string aRelativePath, CancellationToken aCt = default) =>
            objFiles.TryGetValue((aProjectId, aRelativePath), out var vContent)
                ? Task.FromResult(vContent)
                : Task.FromException<string>(new FileNotFoundException(aRelativePath));

        public Task SaveAsync(int aProjectId, string aRelativePath, string aContent, CancellationToken aCt = default)
        {
            objFiles[(aProjectId, aRelativePath)] = aContent;
            Saved.Add((aProjectId, aRelativePath, aContent));
            return Task.CompletedTask;
        }

    }

    private sealed class FakeProcessLauncher : IProcessLauncher
    {
        /// <summary>The exit code the next <see cref="RunAsync"/> reports — 0 (success) unless a test needs a failing build (REQ-FN-022).</summary>
        public int ExitCode { get; set; }

        public Task OpenWithDefaultAppAsync(string aFilePath, CancellationToken aCt = default) => Task.CompletedTask;

        public Task<int> RunAsync(string aCommand, string aArguments, string aWorkingDirectory, Action<string> aOnOutputLine, CancellationToken aCt = default)
        {
            aOnOutputLine("build output");
            return Task.FromResult(ExitCode);
        }
    }

    private sealed class FakeAutoRouter : IAutoRouter
    {
        public FakeAutoRouter(ConnectedModel? aPick) => Pick = aPick;

        public ConnectedModel? Pick { get; set; }

        public int Calls { get; private set; }

        /// <summary>Why the fake says it picked <see cref="Pick"/>; <see langword="null"/> uses the interface's plain default.</summary>
        public string? Reason { get; set; }

        public Task<ConnectedModel?> ChooseAsync(string aRequest, int aSessionId, int aRoleId, CancellationToken aCt = default)
        {
            Calls++;
            return Task.FromResult(Pick);
        }

        public Task<RoutingDecision?> DecideAsync(string aRequest, int aSessionId, int aRoleId, CancellationToken aCt = default)
        {
            Calls++;
            return Task.FromResult<RoutingDecision?>(Pick is null ? null : new RoutingDecision(Pick, Reason ?? "Automatic: chosen for this work"));
        }
    }

    private sealed class FakeLlmProviderFactory : IAgentLlmProviderFactory
    {
        private readonly ILlmProvider objProvider;

        public FakeLlmProviderFactory(ILlmProvider aProvider) => objProvider = aProvider;

        public Task<ILlmProvider> CreateAsync(ConnectedModel aModel, CancellationToken aCt = default) => Task.FromResult(objProvider);
    }

    /// <summary>
    /// Hands back a different fake provider per <see cref="ConnectedModel.ModelId"/> — the fallback
    /// chain (REQ-FN-021) walks several real model ids, so a single-provider fake cannot tell them
    /// apart.
    /// </summary>
    private sealed class RoutingFakeLlmProviderFactory : IAgentLlmProviderFactory
    {
        private readonly IReadOnlyDictionary<int, ILlmProvider> objProvidersByModelId;

        public RoutingFakeLlmProviderFactory(IReadOnlyDictionary<int, ILlmProvider> aProvidersByModelId) => objProvidersByModelId = aProvidersByModelId;

        public Task<ILlmProvider> CreateAsync(ConnectedModel aModel, CancellationToken aCt = default) =>
            objProvidersByModelId.TryGetValue(aModel.ModelId, out var vProvider)
                ? Task.FromResult(vProvider)
                : throw new InvalidOperationException($"The test did not set up a fake provider for model {aModel.ModelId}.");
    }

    /// <summary>
    /// A scripted streaming chat client standing in for a real TechieRag provider (Coding Standards
    /// §Testability). Each queued <see cref="LlmResponse"/> is one model call, streamed as two text
    /// deltas (its content split in half), then its tool calls, then the completed event.
    /// </summary>
    private sealed class FakeLlmProvider : ILlmProvider
    {
        private readonly Queue<LlmResponse> objResponses;
        private readonly Exception? objFailFirstWith;
        private bool objHasFailedOnce;

        public FakeLlmProvider(params LlmResponse[] aResponses)
        {
            objResponses = new Queue<LlmResponse>(aResponses);
        }

        /// <summary>Throws <paramref name="aFailure"/> when the first stream is read, before any delta, standing in for a real model that is rate-limited or unavailable (REQ-FN-021).</summary>
        public FakeLlmProvider(Exception aFailure)
        {
            objResponses = new Queue<LlmResponse>();
            objFailFirstWith = aFailure;
        }

        public string Name => "Fake";

        /// <summary>Overrides <see cref="ModelName"/> for a test that must tell several fake models apart (REQ-FN-021, REQ-FN-026).</summary>
        public string? ModelNameOverride { get; init; }

        /// <summary>When set, the stream throws this after its first delta has been yielded (a model that fails part-way).</summary>
        public Exception? FailAfterFirstDelta { get; init; }

        /// <summary>When set, the stream waits on this after its first delta, so a test can observe that delta before the model "finishes".</summary>
        public TaskCompletionSource? GateAfterFirstDelta { get; init; }

        /// <summary>How many times a stream was opened on this provider.</summary>
        public int StreamCount { get; private set; }

        /// <summary>The text of every message each stream was opened with, in order (the system prompt first).</summary>
        public List<IReadOnlyList<string>> Seen { get; } = [];

        public string ModelName => ModelNameOverride ?? "fake-model";

        public bool SupportsToolCalling => true;

        public bool SupportsStreaming => true;

#pragma warning disable CS0067 // never raised by this fake; the interface requires it
        public event EventHandler<LlmCompletionEventArgs>? OnCompletionCompleted;
#pragma warning restore CS0067

        public Task<LlmResponse> CompleteAsync(string prompt, LlmCompletionOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("AgentActions does not call CompleteAsync.");

        public IAsyncEnumerable<string> CompleteStreamAsync(string prompt, LlmCompletionOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("AgentActions does not call CompleteStreamAsync.");

        public Task<LlmResponse> ChatAsync(IReadOnlyList<ChatMessage> messages, LlmCompletionOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("AgentActions streams every turn through ChatStreamEventsAsync (REQ-FN-027).");

        public IAsyncEnumerable<string> ChatStreamAsync(IReadOnlyList<ChatMessage> messages, LlmCompletionOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("AgentActions streams every turn through ChatStreamEventsAsync (REQ-FN-027).");

        public async IAsyncEnumerable<LlmStreamEvent> ChatStreamEventsAsync(
            IReadOnlyList<ChatMessage> messages,
            LlmCompletionOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            StreamCount++;
            Seen.Add(messages.Select(aMessage => aMessage.Content ?? string.Empty).ToList());

            if (objFailFirstWith is not null && !objHasFailedOnce)
            {
                objHasFailedOnce = true;
                throw objFailFirstWith;
            }

            if (objResponses.Count == 0)
            {
                throw new InvalidOperationException("The test did not queue enough scripted responses.");
            }

            var vResponse = objResponses.Dequeue();
            var vContent = vResponse.Content ?? string.Empty;
            var vHalf = vContent.Length / 2;
            var vPieces = vContent.Length == 0 ? Array.Empty<string>() : new[] { vContent[..vHalf], vContent[vHalf..] }.Where(p => p.Length > 0).ToArray();

            for (var vIndex = 0; vIndex < vPieces.Length; vIndex++)
            {
                yield return LlmStreamEvent.FromText(vPieces[vIndex]);

                if (vIndex == 0 && GateAfterFirstDelta is not null)
                {
                    await GateAfterFirstDelta.Task.WaitAsync(cancellationToken);
                }

                if (vIndex == 0 && FailAfterFirstDelta is not null)
                {
                    throw FailAfterFirstDelta;
                }
            }

            foreach (var vToolCall in vResponse.ToolCalls ?? [])
            {
                yield return LlmStreamEvent.FromToolCall(vToolCall);
            }

            yield return LlmStreamEvent.FromCompleted(vResponse.Usage, vResponse.HasToolCalls ? "tool_calls" : "stop", ModelName);
        }

        public Task<T> CompleteAsync<T>(string prompt, LlmCompletionOptions? options = null, CancellationToken cancellationToken = default) where T : class =>
            throw new NotSupportedException("AgentActions does not call the typed CompleteAsync.");

        public int EstimateTokenCount(string text) => text.Length / 4;
    }
}
