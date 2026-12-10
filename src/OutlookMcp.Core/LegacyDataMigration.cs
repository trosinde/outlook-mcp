namespace OutlookMcp.Core;

/// <summary>
/// Moves audit database and logs from the folder used up to 0.2.0-rc.1 (%LOCALAPPDATA%\OutlookMcp) to
/// <see cref="AppPaths.DataDirectory"/> (%LOCALAPPDATA%\OutlookMcpData). The old folder is the Velopack install
/// folder now and is deleted on uninstall. Runs once at manager start; existing data is never overwritten.
/// </summary>
public static class LegacyDataMigration
{
    private static readonly string[] DatabaseFiles = ["audit.db", "audit.db-wal", "audit.db-shm"];

    public static string LegacyDirectoryFor(string? instance) =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppPaths.Folder(ProductInfo.InstallFolderName, instance));

    /// <summary>Returns true when data was moved.</summary>
    public static bool Run(AppPaths paths, string legacyDirectory)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentException.ThrowIfNullOrWhiteSpace(legacyDirectory);

        var legacyDatabase = Path.Combine(legacyDirectory, DatabaseFiles[0]);
        var legacyLogs = Path.Combine(legacyDirectory, "logs");
        if (!File.Exists(legacyDatabase) && !Directory.Exists(legacyLogs))
        {
            return false;
        }

        if (File.Exists(paths.AuditDatabase) || Directory.Exists(paths.LogDirectory))
        {
            return false;
        }

        Directory.CreateDirectory(paths.DataDirectory);
        foreach (var name in DatabaseFiles)
        {
            var source = Path.Combine(legacyDirectory, name);
            if (File.Exists(source))
            {
                File.Move(source, Path.Combine(paths.DataDirectory, name));
            }
        }

        if (Directory.Exists(legacyLogs))
        {
            Directory.Move(legacyLogs, paths.LogDirectory);
        }

        return true;
    }
}
