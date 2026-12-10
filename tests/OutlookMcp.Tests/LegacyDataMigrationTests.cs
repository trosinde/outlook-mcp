using OutlookMcp.Core;

namespace OutlookMcp.Tests;

/// <summary>Data written by 0.2.0-rc.1 (%LOCALAPPDATA%\OutlookMcp) moves to %LOCALAPPDATA%\OutlookMcpData once.</summary>
public sealed class LegacyDataMigrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "outlookmcp-migration-" + Guid.NewGuid().ToString("N"));
    private readonly AppPaths _paths;
    private readonly string _legacy;

    public LegacyDataMigrationTests()
    {
        _paths = AppPaths.FromRoots(Path.Combine(_root, "roaming"), Path.Combine(_root, "local"));
        _legacy = Path.Combine(_root, "local", "OutlookMcp");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Moves_audit_database_and_logs()
    {
        Directory.CreateDirectory(Path.Combine(_legacy, "logs"));
        File.WriteAllText(Path.Combine(_legacy, "audit.db"), "db");
        File.WriteAllText(Path.Combine(_legacy, "audit.db-wal"), "wal");
        File.WriteAllText(Path.Combine(_legacy, "logs", "manager-20261201.log"), "log");

        Assert.True(LegacyDataMigration.Run(_paths, _legacy));

        Assert.Equal("db", File.ReadAllText(_paths.AuditDatabase));
        Assert.Equal("wal", File.ReadAllText(_paths.AuditDatabase + "-wal"));
        Assert.True(File.Exists(Path.Combine(_paths.LogDirectory, "manager-20261201.log")));
        Assert.False(File.Exists(Path.Combine(_legacy, "audit.db")));
        Assert.False(Directory.Exists(Path.Combine(_legacy, "logs")));
    }

    [Fact]
    public void Does_nothing_without_legacy_data()
    {
        Assert.False(LegacyDataMigration.Run(_paths, _legacy));
        Assert.False(Directory.Exists(_paths.DataDirectory));
    }

    [Fact]
    public void Never_overwrites_existing_data()
    {
        Directory.CreateDirectory(_legacy);
        File.WriteAllText(Path.Combine(_legacy, "audit.db"), "old");
        Directory.CreateDirectory(_paths.DataDirectory);
        File.WriteAllText(_paths.AuditDatabase, "new");

        Assert.False(LegacyDataMigration.Run(_paths, _legacy));

        Assert.Equal("new", File.ReadAllText(_paths.AuditDatabase));
        Assert.Equal("old", File.ReadAllText(Path.Combine(_legacy, "audit.db")));
    }

    [Fact]
    public void Legacy_folder_of_the_current_user()
    {
        Assert.Equal("OutlookMcp", Path.GetFileName(LegacyDataMigration.LegacyDirectoryFor(null)));
        Assert.Equal("OutlookMcp-it-1", Path.GetFileName(LegacyDataMigration.LegacyDirectoryFor("it-1")));
    }
}
