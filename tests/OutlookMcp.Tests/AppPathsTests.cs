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
        Assert.Equal(Path.Combine(Local, "OutlookMcp", "audit.db"), paths.AuditDatabase);
        Assert.Equal(Path.Combine(Local, "OutlookMcp", "logs"), paths.LogDirectory);
    }

    [Fact]
    public void Test_instance_uses_separate_folders()
    {
        var paths = AppPaths.FromRoots(Roaming, Local, "it-1");

        Assert.Equal(Path.Combine(Roaming, "OutlookMcp-it-1"), paths.SettingsDirectory);
        Assert.Equal(Path.Combine(Local, "OutlookMcp-it-1"), paths.DataDirectory);
    }

    [Fact]
    public void Current_user_paths_end_in_the_product_folder()
    {
        var paths = AppPaths.ForCurrentUser(null);

        Assert.Equal("OutlookMcp", Path.GetFileName(paths.SettingsDirectory));
        Assert.Equal("OutlookMcp", Path.GetFileName(paths.DataDirectory));
    }

    [Fact]
    public void Empty_roots_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => AppPaths.FromRoots("", Local));
        Assert.Throws<ArgumentException>(() => AppPaths.FromRoots(Roaming, " "));
    }
}
