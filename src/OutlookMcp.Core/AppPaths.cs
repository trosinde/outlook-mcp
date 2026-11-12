namespace OutlookMcp.Core;

/// <summary>Where settings, audit data and logs live (spec section 7). Everything is in the user profile.</summary>
public sealed record AppPaths(string SettingsDirectory, string DataDirectory)
{
    /// <summary>%APPDATA%\OutlookMcp\settings.json</summary>
    public string SettingsFile => Path.Combine(SettingsDirectory, "settings.json");

    /// <summary>%LOCALAPPDATA%\OutlookMcp\audit.db</summary>
    public string AuditDatabase => Path.Combine(DataDirectory, "audit.db");

    /// <summary>%LOCALAPPDATA%\OutlookMcp\logs\</summary>
    public string LogDirectory => Path.Combine(DataDirectory, "logs");

    public static AppPaths FromRoots(string roamingAppData, string localAppData, string? instance = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roamingAppData);
        ArgumentException.ThrowIfNullOrWhiteSpace(localAppData);

        var folder = InstanceName.Parse(instance) is { } name
            ? $"{ProductInfo.FolderName}-{name}"
            : ProductInfo.FolderName;
        return new AppPaths(Path.Combine(roamingAppData, folder), Path.Combine(localAppData, folder));
    }

    public static AppPaths ForCurrentUser(string? instance) =>
        FromRoots(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            instance);
}
