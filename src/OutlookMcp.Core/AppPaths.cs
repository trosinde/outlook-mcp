namespace OutlookMcp.Core;

/// <summary>Where settings, audit data and logs live (spec section 7). Everything is in the user profile.</summary>
public sealed record AppPaths(string SettingsDirectory, string DataDirectory)
{
    /// <summary>%APPDATA%\OutlookMcp\settings.json</summary>
    public string SettingsFile => Path.Combine(SettingsDirectory, "settings.json");

    /// <summary>%LOCALAPPDATA%\OutlookMcpData\audit.db</summary>
    public string AuditDatabase => Path.Combine(DataDirectory, "audit.db");

    /// <summary>%LOCALAPPDATA%\OutlookMcpData\logs\</summary>
    public string LogDirectory => Path.Combine(DataDirectory, "logs");

    public static AppPaths FromRoots(string roamingAppData, string localAppData, string? instance = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roamingAppData);
        ArgumentException.ThrowIfNullOrWhiteSpace(localAppData);

        return new AppPaths(
            Path.Combine(roamingAppData, Folder(ProductInfo.FolderName, instance)),
            Path.Combine(localAppData, Folder(ProductInfo.DataFolderName, instance)));
    }

    /// <summary>Folder name with the suffix of a test instance, e.g. "OutlookMcpData-it-1".</summary>
    internal static string Folder(string baseName, string? instance) =>
        InstanceName.Parse(instance) is { } name ? $"{baseName}-{name}" : baseName;

    public static AppPaths ForCurrentUser(string? instance) =>
        FromRoots(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            instance);
}
