using System.Net;
using System.Reflection;
using Chatur.Core.Actions;
using Chatur.Core.Models;
using Chatur.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using TechieRag.Llm;
using Xunit;

namespace Chatur.Tests.Models;

/// <summary>
/// <see cref="TechieRagSubscriptionSignIn"/> with TechieRag's real provider against a stand-in for OpenAI's
/// sign-in service. No request leaves this machine and no real account is used. TechieRag keeps its transport
/// seam internal and refuses a loopback issuer, so the stand-in is set by reflection, here only.
/// </summary>
public sealed class TechieRagSubscriptionSignInTests : MigratedDatabaseFixture
{
    /// <summary>
    /// When the owner chooses subscription sign-in and enters the code, then the code was shown first and the
    /// provider is listed as connected, its session filed in the secret store (REQ-FN-016, REQ-FN-017).
    /// </summary>
    [Fact]
    public async Task AnEnteredCodeListsTheProviderConnected()
    {
        var vSecrets = new InMemorySecretStore();
        var vActions = Actions(vSecrets, new SignInDouble(HttpStatusCode.OK), TimeSpan.FromSeconds(10));
        SignInCodePrompt? vShown = null;

        await vActions.AddSubscriptionAsync("ChatGPT", ProviderActions.ChatGptSubscriptionConnector, (aPrompt, _) =>
        {
            vShown = aPrompt;
            return Task.CompletedTask;
        });

        Assert.Equal("ABCD-1234", vShown?.UserCode);
        var vProvider = Assert.Single(await vActions.ListAsync());
        Assert.Equal(ProviderState.Connected, vProvider.State);
        Assert.True(vSecrets.Contains(SecretSubscriptionSessionStore.SecretNameFor(LlmConnectorCatalog.ChatGptSubscriptionName, null)));
    }

    /// <summary>When the service refuses to give a code, then the failure names its answer and nothing is saved (REQ-FN-016).</summary>
    [Fact]
    public async Task ARefusedCodeRequestSaysWhyAndSavesNothing()
    {
        var vActions = Actions(new InMemorySecretStore(), new SignInDouble(HttpStatusCode.TooManyRequests), TimeSpan.FromSeconds(10));

        var vException = await Assert.ThrowsAsync<SubscriptionSignInException>(() => Add(vActions));

        Assert.Equal(SubscriptionSignInException.CodeRejected, vException.Code);
        Assert.Contains("429", vException.Message);
        Assert.Empty(await vActions.ListAsync());
    }

    /// <summary>When the service never answers, then the wait ends and says so instead of hanging (REQ-FN-016).</summary>
    [Fact]
    public async Task ASilentServiceEndsTheWaitAndSaysSo()
    {
        var vActions = Actions(new InMemorySecretStore(), new SignInDouble(null), TimeSpan.FromSeconds(1));

        var vException = await Assert.ThrowsAsync<TimeoutException>(() => Add(vActions));

        Assert.Contains("did not answer with a code", vException.Message);
        Assert.Empty(await vActions.ListAsync());
    }

    /// <summary>When the service cannot be reached, then the failure says that (REQ-FN-016).</summary>
    [Fact]
    public async Task AnUnreachableServiceSaysSo()
    {
        var vActions = Actions(new InMemorySecretStore(), new SignInDouble(null, aUnreachable: true), TimeSpan.FromSeconds(10));

        var vException = await Assert.ThrowsAsync<HttpRequestException>(() => Add(vActions));

        Assert.Contains("could not be reached", vException.Message);
    }

    private static Task<ModelProvider> Add(ProviderActions aActions) =>
        aActions.AddSubscriptionAsync("ChatGPT", ProviderActions.ChatGptSubscriptionConnector, (_, _) => Task.CompletedTask);

    private ProviderActions Actions(InMemorySecretStore aSecrets, HttpMessageHandler aService, TimeSpan aCodeWait)
    {
        var vSignIn = new TechieRagSubscriptionSignIn(
            new SecretSubscriptionSessionStore(aSecrets),
            NullLoggerFactory.Instance,
            aOptions => typeof(ChatGptSubscriptionOptions)
                .GetProperty("Handler", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!
                .SetValue(aOptions, aService),
            aCodeWait);
        return new ProviderActions(CreateFactory(), aSecrets, new FakeLlmConnectionProbe(), vSignIn);
    }

    /// <summary>A stand-in for the device-code service: every request gets the status given, no answer at all, or no connection.</summary>
    private sealed class SignInDouble : HttpMessageHandler
    {
        private readonly HttpStatusCode? objStatus;
        private readonly bool objUnreachable;

        public SignInDouble(HttpStatusCode? aStatus, bool aUnreachable = false)
        {
            objStatus = aStatus;
            objUnreachable = aUnreachable;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (objUnreachable)
            {
                throw new HttpRequestException("No such host is known.");
            }

            if (objStatus is null)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }

            var vPath = request.RequestUri!.AbsolutePath;
            var vBody = vPath.EndsWith("/usercode", StringComparison.Ordinal)
                ? """{"device_auth_id":"device-1","user_code":"ABCD-1234","interval":"1"}"""
                : vPath.EndsWith("/deviceauth/token", StringComparison.Ordinal)
                    ? """{"authorization_code":"made-up-code","code_challenge":"made-up","code_verifier":"made-up"}"""
                    : """{"access_token":"made-up-access","refresh_token":"made-up-refresh","id_token":"made-up.e30.made-up","expires_in":3600}""";
            return new HttpResponseMessage(objStatus!.Value) { Content = new StringContent(vBody, System.Text.Encoding.UTF8, "application/json") };
        }
    }
}
