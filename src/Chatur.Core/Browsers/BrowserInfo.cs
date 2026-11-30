namespace Chatur.Core.Browsers;

/// <summary>How a browser is started, so the launch itself is plain data that a test can read (REQ-FN-556).</summary>
public enum BrowserKind
{
    /// <summary>Whatever this computer opens web addresses with.</summary>
    SystemDefault,

    /// <summary>A Mac application bundle, started with <c>open -a</c>.</summary>
    MacApp,

    /// <summary>A Windows program, started with the address as its argument.</summary>
    WindowsExe
}

/// <summary>One browser a web project can be opened in (REQ-UI-134).</summary>
/// <param name="Id">The stable key the choice is kept under: <c>default</c>, a Mac bundle identifier or a Windows Start menu key.</param>
/// <param name="Name">What the list shows, e.g. <c>Google Chrome</c>.</param>
/// <param name="Kind">How the browser is started.</param>
/// <param name="Command">The application's path (Mac) or program's path (Windows); empty for the computer's default.</param>
/// <param name="Detail">For the computer's default, the browser it currently is, when known; otherwise empty.</param>
public sealed record BrowserInfo(string Id, string Name, BrowserKind Kind, string Command, string Detail = "")
{
    /// <summary>The id of the first entry of every list: the computer's own default.</summary>
    public const string DefaultId = "default";

    /// <summary>The first entry of every list (REQ-UI-134).</summary>
    /// <param name="aDetail">The browser the computer's default currently is, when known.</param>
    public static BrowserInfo SystemDefault(string aDetail = "") =>
        new(DefaultId, "Default browser", BrowserKind.SystemDefault, string.Empty, aDetail);
}
