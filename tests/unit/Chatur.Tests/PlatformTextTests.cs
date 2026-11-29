using Chatur.Core.Platform;
using Xunit;

namespace Chatur.Tests;

/// <summary>Tests for <see cref="PlatformText"/>: the words a screen writes differently on a Mac and on Windows.</summary>
public sealed class PlatformTextTests
{
    /// <summary>
    /// When the Project menu writes Build, Run and Stop's shortcuts (and Tools ▸ Settings'), then a Mac reads ⌘B, ⌘R,
    /// ⇧⌘R and ⌘, and Windows reads Ctrl+B, Ctrl+R, Ctrl+Shift+R and Ctrl+, — the keys shortcuts.js listens for
    /// (REQ-UI-073). Until 29 Nov 2026 every platform read ⌘ and nothing listened for Build, Run or Stop.
    /// </summary>
    [Fact(DisplayName = "REQ-UI-073 menu shortcuts read Cmd on a Mac and Ctrl on Windows")]
    public void ShortcutLabelsPerPlatform()
    {
        Assert.Equal("⌘B", PlatformText.Shortcut("B", false, true));
        Assert.Equal("⌘R", PlatformText.Shortcut("R", false, true));
        Assert.Equal("⇧⌘R", PlatformText.Shortcut("R", true, true));
        Assert.Equal("⌘,", PlatformText.Shortcut(",", false, true));

        Assert.Equal("Ctrl+B", PlatformText.Shortcut("B", false, false));
        Assert.Equal("Ctrl+R", PlatformText.Shortcut("R", false, false));
        Assert.Equal("Ctrl+Shift+R", PlatformText.Shortcut("R", true, false));
        Assert.Equal("Ctrl+,", PlatformText.Shortcut(",", false, false));
    }

    /// <summary>
    /// When Prerequisites decides whether to show "Started from Finder … Homebrew", then it shows on a Mac only:
    /// Finder and Homebrew mean nothing on Windows (REQ-UI-017 page, 29 Nov 2026 screen walk).
    /// </summary>
    [Fact(DisplayName = "REQ-UI-017 the Finder and Homebrew note shows on a Mac only")]
    public void FinderNoteOnlyOnMac()
    {
        Assert.True(PlatformText.ShowsFinderPathNoteOn(true));
        Assert.False(PlatformText.ShowsFinderPathNoteOn(false));
    }
}
