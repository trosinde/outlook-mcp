using OutlookMcp.Core.Updates;

namespace OutlookMcp.Tests;

public class UpdatePolicyTests
{
    [Theory]
    [InlineData("2.1.0-rc.1", true)]
    [InlineData("2.1.0", false)]
    [InlineData("", false)]
    public void Prerelease_installation_follows_prereleases(string installed, bool expected)
    {
        Assert.Equal(expected, UpdatePolicy.IncludePrereleases(installed));
    }

    [Fact]
    public void Running_manager_checks_every_six_hours()
    {
        Assert.Equal(TimeSpan.FromHours(6), UpdatePolicy.CheckInterval);
    }
}
