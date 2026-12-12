using System.Data;
using Chatur.Core.Data;
using Microsoft.Data.Sqlite;

namespace Chatur.Tests.Support;

/// <summary>
/// Opens connections to one temporary SQLite file, exactly as <c>SqliteConnectionFactory</c> does for
/// the real heads (Chatur.Core.Data.SqliteConnectionFactory) — a test supplies a connection string to
/// a temporary file instead of reading <c>IAppPaths.DatabasePath</c> (Coding Standards §Testability).
/// </summary>
public sealed class TestDbConnectionFactory : IDbConnectionFactory
{
    private readonly string objConnectionString;

    /// <summary>Creates the factory over an already-migrated database file.</summary>
    /// <param name="aConnectionString">A SQLite connection string, e.g. <c>Data Source=/tmp/x.db</c>.</param>
    public TestDbConnectionFactory(string aConnectionString)
    {
        objConnectionString = ScratchOnly(aConnectionString);
    }

    /// <summary>
    /// Returns <paramref name="aConnectionString"/> unchanged when it names an in-memory database or a file inside this test
    /// project's own build folder (<see cref="AppContext.BaseDirectory"/>, which holds <see cref="TestScratch.Root"/>); refuses anything else — above all the owner's own Chatur database under the
    /// app-data folder — by throwing, so no test can open it. Every test that opens a SQLite file goes through this.
    /// </summary>
    /// <param name="aConnectionString">A SQLite connection string, e.g. <c>Data Source=/…/scratch/x.db</c>.</param>
    /// <returns>The same connection string.</returns>
    /// <exception cref="InvalidOperationException">The database is outside the test build folder.</exception>
    public static string ScratchOnly(string aConnectionString)
    {
        var vBuilder = new SqliteConnectionStringBuilder(aConnectionString);
        if (vBuilder.Mode == SqliteOpenMode.Memory || vBuilder.DataSource == ":memory:")
        {
            return aConnectionString;
        }

        var vFullPath = Path.GetFullPath(vBuilder.DataSource);
        var vTestFolder = Path.GetFullPath(AppContext.BaseDirectory);
        if (!vFullPath.StartsWith(vTestFolder, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"A test refused to open a database outside the test build folder ({vTestFolder}): {vFullPath}");
        }

        return aConnectionString;
    }

    /// <inheritdoc />
    public IDbConnection OpenConnection()
    {
        var vConnection = new SqliteConnection(objConnectionString);
        vConnection.Open();

        using var vPragma = vConnection.CreateCommand();
        vPragma.CommandText = "PRAGMA foreign_keys = ON;";
        vPragma.ExecuteNonQuery();

        return vConnection;
    }
}
