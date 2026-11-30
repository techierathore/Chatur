using System.Collections.Concurrent;
using Chatur.Core.Browsers;
using Microsoft.Extensions.Logging;

namespace Chatur.WebHarness.Services;

/// <summary>
/// Records every request to open an address in a browser and starts nothing, so a headless check never opens a real
/// browser on the desktop of whoever runs it (REQ-FN-556). The check reads the record from <c>/test/browser-launches</c>.
/// </summary>
public sealed class RecordingBrowserLauncher : IBrowserLauncher
{
    private readonly ConcurrentQueue<BrowserLaunchRecord> objLaunches = new();
    private readonly ILogger<RecordingBrowserLauncher> objLogger;

    /// <summary>Creates the recorder.</summary>
    /// <param name="aLogger">Where every request is logged.</param>
    public RecordingBrowserLauncher(ILogger<RecordingBrowserLauncher> aLogger)
    {
        objLogger = aLogger;
    }

    /// <inheritdoc />
    public Task OpenAsync(string aUrl, BrowserInfo aBrowser, CancellationToken aCt = default)
    {
        var vPlan = BrowserLaunchPlan.For(aBrowser, aUrl);
        objLaunches.Enqueue(new BrowserLaunchRecord(aUrl, aBrowser.Id, aBrowser.Name, aBrowser.Kind.ToString(), vPlan?.FileName, vPlan?.Arguments ?? []));
        objLogger.LogInformation("Would open {Url} in {Browser}.", aUrl, aBrowser.Name);
        return Task.CompletedTask;
    }

    /// <summary>Every launch asked for so far, oldest first.</summary>
    public IReadOnlyList<BrowserLaunchRecord> Launches() => [.. objLaunches];

    /// <summary>Forgets the record.</summary>
    public void Clear() => objLaunches.Clear();
}

/// <summary>One recorded launch (REQ-FN-556).</summary>
/// <param name="Url">The address.</param>
/// <param name="BrowserId">The chosen browser's id.</param>
/// <param name="BrowserName">The chosen browser's name.</param>
/// <param name="Kind">How it would have been started.</param>
/// <param name="FileName">The program that would have been started; none for the computer's default.</param>
/// <param name="Arguments">Its arguments.</param>
public sealed record BrowserLaunchRecord(string Url, string BrowserId, string BrowserName, string Kind, string? FileName, IReadOnlyList<string> Arguments);
