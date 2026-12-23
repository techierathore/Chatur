using Chatur.Core.Actions;
using Microsoft.Extensions.Logging;
using TechieRag.Abstractions;
using TechieRag.Llm;

namespace Chatur.Core.Models;

/// <summary>
/// <see cref="ISubscriptionSignIn"/> over TechieRag's <see cref="ChatGptSubscriptionLlmProvider"/>
/// (REQ-FN-016; "Every model call goes through TechieRag"). Chatur runs no OAuth of its own: TechieRag
/// asks OpenAI for the device code and polls for the authorisation; this class only relays the code to
/// the caller and gives TechieRag the secret-store-backed session store.
/// </summary>
public sealed class TechieRagSubscriptionSignIn : ISubscriptionSignIn
{
    /// <summary>How long OpenAI has to answer with a sign-in code before the owner is told it did not.</summary>
    private static readonly TimeSpan CodeRequestLimit = TimeSpan.FromSeconds(30);

    private readonly ISubscriptionSessionStore objSessions;
    private readonly ILoggerFactory objLoggerFactory;
    private readonly Action<ChatGptSubscriptionOptions>? objConfigure;
    private readonly TimeSpan objCodeWait = CodeRequestLimit;

    /// <summary>Creates the sign-in.</summary>
    /// <param name="aSessions">Where TechieRag keeps the signed-in session.</param>
    /// <param name="aLoggerFactory">Gives TechieRag's provider its logger; it never receives a token.</param>
    public TechieRagSubscriptionSignIn(ISubscriptionSessionStore aSessions, ILoggerFactory aLoggerFactory)
    {
        objSessions = aSessions;
        objLoggerFactory = aLoggerFactory;
    }

    /// <summary>Creates the sign-in with its own wait and TechieRag options; the unit tests stand in for OpenAI's service this way.</summary>
    /// <param name="aSessions">Where TechieRag keeps the signed-in session.</param>
    /// <param name="aLoggerFactory">Gives TechieRag's provider its logger.</param>
    /// <param name="aConfigure">Changes the options before TechieRag's provider is built.</param>
    /// <param name="aCodeWait">How long the service has to answer with a sign-in code.</param>
    public TechieRagSubscriptionSignIn(ISubscriptionSessionStore aSessions, ILoggerFactory aLoggerFactory, Action<ChatGptSubscriptionOptions> aConfigure, TimeSpan aCodeWait)
        : this(aSessions, aLoggerFactory)
    {
        objConfigure = aConfigure;
        objCodeWait = aCodeWait;
    }

    /// <inheritdoc />
    public async Task SignInAsync(string aModelIdentifier, Func<SignInCodePrompt, CancellationToken, Task> aOnCode, CancellationToken aCt = default)
    {
        // The provider itself, not TechieRagBuilder.GetLlmProvider(): the builder hands back its retry
        // wrapper, which has no SignInAsync, so the sign-in is started on TechieRag's own public
        // ChatGptSubscriptionLlmProvider directly.
        var vOptions = new ChatGptSubscriptionOptions { Model = aModelIdentifier, SessionStore = objSessions };
        objConfigure?.Invoke(vOptions);

        // The limit is only on getting the code: once it is shown the owner has as long as the code lasts.
        using var vWait = CancellationTokenSource.CreateLinkedTokenSource(aCt);
        vWait.CancelAfter(objCodeWait);
        var vCodeShown = false;
        using var vProvider = new ChatGptSubscriptionLlmProvider(
            (aPrompt, aToken) =>
            {
                vCodeShown = true;
                vWait.CancelAfter(Timeout.InfiniteTimeSpan);
                return aOnCode(new SignInCodePrompt(aPrompt.VerificationUri.AbsoluteUri, aPrompt.UserCode, aPrompt.ExpiresAt), aToken);
            },
            vOptions,
            objLoggerFactory.CreateLogger<ChatGptSubscriptionLlmProvider>());

        try
        {
            await vProvider.SignInAsync(vWait.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException vException) when (!aCt.IsCancellationRequested)
        {
            throw new TimeoutException(
                vCodeShown
                    ? "OpenAI's sign-in service stopped answering. Nothing was saved; press Add to try again."
                    : $"OpenAI's sign-in service did not answer with a code within {Math.Ceiling(objCodeWait.TotalSeconds)} seconds. Nothing was saved; check the connection and press Add to try again.",
                vException);
        }
        catch (HttpRequestException vException)
        {
            throw new HttpRequestException($"OpenAI's sign-in service could not be reached: {vException.Message}", vException, vException.StatusCode);
        }
    }
}
