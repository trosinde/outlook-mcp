using OutlookMcp.Core.Configuration;
using Shouldly;

namespace OutlookMcp.Tests.Configuration;

public class AppPathsTests
{
    [Fact]
    public void Paths_FollowSpecification()
    {
        var roaming = Path.Combine("roaming", "OutlookMcp");
        var local = Path.Combine("local", "OutlookMcp");
        var paths = new AppPaths(roaming, local);

        paths.SettingsFile.ShouldBe(Path.Combine(roaming, "settings.json"));
        paths.AuditDatabase.ShouldBe(Path.Combine(local, "audit.db"));
        paths.LogDirectory.ShouldBe(Path.Combine(local, "logs"));
    }

    [Fact]
    public void ForCurrentUser_UsesAppFolder()
    {
        var paths = AppPaths.ForCurrentUser();

        Path.GetFileName(paths.RoamingDirectory).ShouldBe(AppPaths.AppFolderName);
        Path.GetFileName(paths.LocalDirectory).ShouldBe(AppPaths.AppFolderName);
    }
}
