using OutlookMcp.Core;

namespace OutlookMcp.Tests;

public class AppPathsTests
{
    private static readonly string Roaming = Path.Combine(Path.GetTempPath(), "roaming");
    private static readonly string Local = Path.Combine(Path.GetTempPath(), "local");

    [Fact]
    public void Files_follow_spec_section_7()
    {
        var paths = AppPaths.FromRoots(Roaming, Local);

        Assert.Equal(Path.Combine(Roaming, "OutlookMcp", "settings.json"), paths.SettingsFile);
        Assert.Equal(Path.Combine(Local, "OutlookMcpData", "audit.db"), paths.AuditDatabase);
        Assert.Equal(Path.Combine(Local, "OutlookMcpData", "logs"), paths.LogDirectory);
    }

    [Fact]
    public void Data_folder_is_not_the_installer_folder()
    {
        // Velopack installs into %LOCALAPPDATA%\OutlookMcp and deletes it on uninstall; audit data must survive.
        var paths = AppPaths.FromRoots(Roaming, Local);

        Assert.NotEqual(Path.Combine(Local, ProductInfo.InstallFolderName), paths.DataDirectory);
    }

    [Fact]
    public void Test_instance_uses_separate_folders()
    {
        var paths = AppPaths.FromRoots(Roaming, Local, "it-1");

        Assert.Equal(Path.Combine(Roaming, "OutlookMcp-it-1"), paths.SettingsDirectory);
        Assert.Equal(Path.Combine(Local, "OutlookMcpData-it-1"), paths.DataDirectory);
    }

    [Fact]
    public void Current_user_paths_end_in_the_product_folders()
    {
        var paths = AppPaths.ForCurrentUser(null);

        Assert.Equal("OutlookMcp", Path.GetFileName(paths.SettingsDirectory));
        Assert.Equal("OutlookMcpData", Path.GetFileName(paths.DataDirectory));
    }

    [Fact]
    public void Empty_roots_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => AppPaths.FromRoots("", Local));
        Assert.Throws<ArgumentException>(() => AppPaths.FromRoots(Roaming, " "));
    }
}
