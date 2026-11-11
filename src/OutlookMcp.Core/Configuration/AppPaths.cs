namespace OutlookMcp.Core.Configuration;

/// <summary>
/// File locations in the user profile (no admin rights, R5).
/// Roaming: settings. Local: audit database and technical logs.
/// </summary>
public sealed record AppPaths(string RoamingDirectory, string LocalDirectory)
{
    /// <summary>Folder name below %APPDATA% and %LOCALAPPDATA%.</summary>
    public const string AppFolderName = "OutlookMcp";

    /// <summary>Paths for the current user.</summary>
    public static AppPaths ForCurrentUser() => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolderName));

    public string SettingsFile => Path.Combine(RoamingDirectory, "settings.json");

    public string AuditDatabase => Path.Combine(LocalDirectory, "audit.db");

    public string LogDirectory => Path.Combine(LocalDirectory, "logs");
}
