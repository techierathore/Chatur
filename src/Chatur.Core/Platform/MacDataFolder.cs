namespace Chatur.Core.Platform;

/// <summary>
/// Where Chatur keeps its own files on a Mac (owner's test of 30 Nov 2026). Chatur is not sandboxed, so the
/// application-data folder MAUI gives it on a Mac is <c>~/Library</c> itself. The per-account folder
/// <c>accounts</c> then lands on <c>~/Library/Accounts</c> (the disk ignores letter case), which macOS
/// protects, and every account's database failed to open: a blank window after sign-in. On a Mac the files
/// therefore live in <c>~/Library/Application Support/com.techierathore.chatur</c>, and the files an
/// older build left loose in <c>~/Library</c> are copied there once, so the device identifier stays the same.
/// </summary>
public static class MacDataFolder
{
    /// <summary>The folder name under <c>Application Support</c>: the app's bundle identifier.</summary>
    public const string BundleFolderName = "com.techierathore.chatur";

    private const string SupportFolderName = "Application Support";

    /// <summary>
    /// The install's files an older build kept loose in <c>~/Library</c>: the database (with its write-ahead
    /// files), and nothing else; the accounts' own files sat in the protected folder and could never be read.
    /// </summary>
    private static readonly string[] objLegacyFiles = ["chatur.db", "chatur.db-wal", "chatur.db-shm"];

    /// <summary>
    /// The folder to keep Chatur's files in, given the application-data folder MAUI reported. Any folder other
    /// than the user's own <c>Library</c> (a sandboxed container, another platform) is returned unchanged.
    /// </summary>
    /// <param name="aAppDataDirectory">The folder MAUI's <c>FileSystem.AppDataDirectory</c> gave.</param>
    /// <param name="aHome">The user's home folder.</param>
    public static string Resolve(string aAppDataDirectory, string aHome)
    {
        var vLibrary = Path.Combine(aHome, "Library");
        return SameFolder(aAppDataDirectory, vLibrary)
            ? Path.Combine(vLibrary, SupportFolderName, BundleFolderName)
            : aAppDataDirectory;
    }

    /// <summary>
    /// Copies the install's files an older build left in <paramref name="aOldFolder"/> into
    /// <paramref name="aNewFolder"/>, once: nothing is copied when the new folder already has a database,
    /// and nothing is ever deleted from the old folder.
    /// </summary>
    /// <param name="aOldFolder">Where an older build kept its files.</param>
    /// <param name="aNewFolder">Where this build keeps them.</param>
    /// <returns>How many files were copied.</returns>
    public static int CopyLegacyFiles(string aOldFolder, string aNewFolder)
    {
        if (SameFolder(aOldFolder, aNewFolder) || File.Exists(Path.Combine(aNewFolder, objLegacyFiles[0])))
        {
            return 0;
        }

        var vCopied = 0;
        foreach (var vName in objLegacyFiles)
        {
            var vSource = Path.Combine(aOldFolder, vName);
            if (!File.Exists(vSource))
            {
                continue;
            }

            Directory.CreateDirectory(aNewFolder);
            File.Copy(vSource, Path.Combine(aNewFolder, vName), overwrite: false);
            vCopied++;
        }

        return vCopied;
    }

    private static bool SameFolder(string aFirst, string aSecond) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(aFirst)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(aSecond)),
            StringComparison.OrdinalIgnoreCase);
}
