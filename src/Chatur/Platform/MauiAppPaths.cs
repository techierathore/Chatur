using Chatur.Core.Platform;

namespace Chatur.Platform;

/// <summary>
/// Roots Chatur's database and log files under <see cref="FileSystem.AppDataDirectory"/> — the real
/// machine's own application-data folder, which survives every update (Architecture §1 Q3, §5
/// "Logging"). A desktop head started by a test keeps them under the repository's
/// <c>tests/.artifacts/app-data/desktop</c> instead, never in the owner's folder (REQ-NFR-010).
/// </summary>
public sealed class MauiAppPaths : IAppPaths
{
    /// <summary>The folder this run keeps its data in, decided once per process.</summary>
    public static string DataFolder { get; } = TestDataGuard.ResolveDataFolder(
        OwnerFolder(), Environment.GetEnvironmentVariable, AppContext.BaseDirectory, "desktop");

    /// <inheritdoc />
    public string AppDataFolder { get; } = DataFolder;

    /// <inheritdoc />
    public string DatabasePath => Path.Combine(AppDataFolder, "chatur.db");

    /// <inheritdoc />
    public string LogFolder { get; } = EnsureFolder(Path.Combine(DataFolder, "logs"));

    /// <summary>
    /// The owner's own folder. On a Mac, MAUI's folder is <c>~/Library</c> itself, whose <c>accounts</c> is
    /// macOS's protected <c>Accounts</c>; Chatur's files go to Application Support instead, with an older
    /// build's database copied there once (<see cref="MacDataFolder"/>, owner's test of 30 Nov 2026).
    /// </summary>
    private static string OwnerFolder()
    {
        // Before the owner's folder is looked at, let alone an older build's files copied into it.
        TestDataGuard.RefuseUnnamedTestStart(Environment.GetEnvironmentVariable, AppContext.BaseDirectory);

        var vMauiFolder = FileSystem.AppDataDirectory;
        if (!OperatingSystem.IsMacCatalyst())
        {
            return vMauiFolder;
        }

        var vFolder = MacDataFolder.Resolve(vMauiFolder, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (!TestDataGuard.IsUnderTest(Environment.GetEnvironmentVariable))
        {
            MacDataFolder.CopyLegacyFiles(vMauiFolder, vFolder);
        }

        return vFolder;
    }

    private static string EnsureFolder(string aPath)
    {
        Directory.CreateDirectory(aPath);
        return aPath;
    }
}
