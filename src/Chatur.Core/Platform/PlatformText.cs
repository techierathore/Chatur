namespace Chatur.Core.Platform;

/// <summary>
/// Words a screen writes differently on a Mac and on Windows: a menu shortcut (⌘ on a Mac, Ctrl elsewhere, REQ-UI-073)
/// and the Prerequisites note about Finder and Homebrew, which is true of the Mac only. Each rule takes the platform
/// as a value so both answers are tested on any machine; the screens call the overloads that ask
/// <see cref="HostPlatform.IsMac"/>.
/// </summary>
public static class PlatformText
{
    /// <summary>A menu shortcut as this machine writes it, e.g. <c>⌘B</c> on a Mac and <c>Ctrl+B</c> elsewhere.</summary>
    /// <param name="aKey">The key, as printed on it: <c>B</c>, <c>R</c>, <c>,</c>.</param>
    /// <param name="aShift">Whether Shift is held too.</param>
    /// <returns>The label the menu item shows beside its name.</returns>
    public static string Shortcut(string aKey, bool aShift = false) => Shortcut(aKey, aShift, HostPlatform.IsMac);

    /// <summary>The rule behind <see cref="Shortcut(string, bool)"/>, for a given platform.</summary>
    /// <param name="aKey">The key, as printed on it.</param>
    /// <param name="aShift">Whether Shift is held too.</param>
    /// <param name="aIsMac">Whether the machine is a Mac.</param>
    /// <returns><c>⇧⌘R</c> on a Mac (Apple's order: Shift before Command), <c>Ctrl+Shift+R</c> elsewhere.</returns>
    public static string Shortcut(string aKey, bool aShift, bool aIsMac) =>
        aIsMac
            ? $"{(aShift ? "⇧" : string.Empty)}⌘{aKey}"
            : $"Ctrl+{(aShift ? "Shift+" : string.Empty)}{aKey}";

    /// <summary>Whether Prerequisites shows the note that Chatur started from Finder reads the shell's PATH (Homebrew).</summary>
    public static bool ShowsFinderPathNote => ShowsFinderPathNoteOn(HostPlatform.IsMac);

    /// <summary>The rule behind <see cref="ShowsFinderPathNote"/>: Finder and Homebrew are the Mac's, so only there.</summary>
    /// <param name="aIsMac">Whether the machine is a Mac.</param>
    /// <returns>True on a Mac only.</returns>
    public static bool ShowsFinderPathNoteOn(bool aIsMac) => aIsMac;
}
