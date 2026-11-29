using Foundation;
using UIKit;

namespace Chatur;

/// <summary>
/// The Mac Catalyst scene delegate named by <c>UIApplicationSceneManifest</c> in Info.plist. Without a
/// scene manifest and this delegate the app quits at its first window on macOS 27.
/// </summary>
/// <remarks>
/// macOS reopens every window the last run left open. Chatur builds each window macOS asks for as a main
/// window, so a run quit with the second window open came back with two main windows (the Mac owner's
/// test, 29 Nov 2026). While the app is starting, only the first window is kept; the second window is
/// opened again by Chatur itself when it is wanted.
/// </remarks>
[Register("SceneDelegate")]
public class SceneDelegate : MauiUISceneDelegate
{
    /// <summary>How long after the first window macOS's restored windows still arrive.</summary>
    private static readonly TimeSpan objStartingWindow = TimeSpan.FromSeconds(3);

    /// <summary>When the first window of this run was connected; null until then.</summary>
    private static DateTime? objFirstConnectUtc;

    /// <inheritdoc />
    public override void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
    {
        var vNow = DateTime.UtcNow;
        if (objFirstConnectUtc is { } vFirst && vNow - vFirst < objStartingWindow)
        {
            // A window restored from the last run, not one Chatur asked for: let macOS forget it.
            UIApplication.SharedApplication.RequestSceneSessionDestruction(session, null, null);
            return;
        }

        objFirstConnectUtc ??= vNow;
        base.WillConnect(scene, session, connectionOptions);
    }
}
