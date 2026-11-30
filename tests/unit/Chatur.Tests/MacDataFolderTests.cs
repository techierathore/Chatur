using Chatur.Core.Platform;
using Xunit;

namespace Chatur.Tests;

/// <summary>
/// Where Chatur keeps its files on a Mac (owner's test of 30 Nov 2026: a blank window after sign-in,
/// because the per-account folder landed on macOS's protected <c>~/Library/Accounts</c>).
/// </summary>
public sealed class MacDataFolderTests : IDisposable
{
    private readonly string objRoot = Path.Combine(Path.GetTempPath(), "chatur-macdata-" + Guid.NewGuid().ToString("N"));

    /// <summary>Deletes the test's own folder.</summary>
    public void Dispose()
    {
        if (Directory.Exists(objRoot))
        {
            Directory.Delete(objRoot, recursive: true);
        }
    }

    /// <summary>
    /// When MAUI reports the user's own Library folder (an app that is not sandboxed), the files go to
    /// Application Support under the bundle identifier, never loose in Library.
    /// </summary>
    [Fact]
    public void LibraryMovesToApplicationSupport()
    {
        var vHome = Path.Combine(objRoot, "home");

        var vFolder = MacDataFolder.Resolve(Path.Combine(vHome, "Library"), vHome);

        Assert.Equal(Path.Combine(vHome, "Library", "Application Support", "com.techierathore.chatur"), vFolder);
    }

    /// <summary>A sandboxed container or any other folder MAUI reports is kept as it is.</summary>
    [Fact]
    public void OtherFolderIsKept()
    {
        var vHome = Path.Combine(objRoot, "home");
        var vContainer = Path.Combine(vHome, "Library", "Containers", "x", "Data", "Library");

        Assert.Equal(vContainer, MacDataFolder.Resolve(vContainer, vHome));
    }

    /// <summary>
    /// An older build's database left in Library is copied to the new folder once, so the device
    /// identifier it holds survives; the old file stays where it was.
    /// </summary>
    [Fact]
    public void LegacyDatabaseIsCopiedOnce()
    {
        var vOld = Path.Combine(objRoot, "Library");
        var vNew = Path.Combine(vOld, "Application Support", MacDataFolder.BundleFolderName);
        Directory.CreateDirectory(vOld);
        File.WriteAllText(Path.Combine(vOld, "chatur.db"), "old");

        Assert.Equal(1, MacDataFolder.CopyLegacyFiles(vOld, vNew));
        File.WriteAllText(Path.Combine(vOld, "chatur.db"), "older still");

        Assert.Equal(0, MacDataFolder.CopyLegacyFiles(vOld, vNew));
        Assert.Equal("old", File.ReadAllText(Path.Combine(vNew, "chatur.db")));
        Assert.True(File.Exists(Path.Combine(vOld, "chatur.db")));
    }

    /// <summary>With nothing left by an older build, nothing is copied and no folder is made.</summary>
    [Fact]
    public void NothingToCopy()
    {
        var vOld = Path.Combine(objRoot, "Library");
        var vNew = Path.Combine(vOld, "Application Support", MacDataFolder.BundleFolderName);
        Directory.CreateDirectory(vOld);

        Assert.Equal(0, MacDataFolder.CopyLegacyFiles(vOld, vNew));
        Assert.False(Directory.Exists(vNew));
    }
}
