using OutlookMcp.Core.Configuration;

namespace OutlookMcp.Tests;

public class LogLevelRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 8, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("information")]
    [InlineData("warning")]
    [InlineData(null)]
    public void Non_debug_levels_are_kept(string? level)
    {
        Assert.Equal(LogLevelRule.Action.Keep, LogLevelRule.Evaluate(new AppSettings { LogLevel = level! }, Now));
    }

    [Fact]
    public void Switching_debug_on_starts_a_24_hour_clock()
    {
        var settings = new AppSettings { LogLevel = "Debug" };

        var action = LogLevelRule.Evaluate(settings, Now);
        LogLevelRule.Apply(settings, action, Now);

        Assert.Equal(LogLevelRule.Action.StartDebugClock, action);
        Assert.Equal(Now.AddHours(24), settings.DebugUntil);
    }

    [Fact]
    public void Debug_within_24_hours_is_kept()
    {
        Assert.Equal(LogLevelRule.Action.Keep, LogLevelRule.Evaluate(new AppSettings { LogLevel = "debug", DebugUntil = Now.AddHours(1) }, Now));
    }

    [Fact]
    public void Debug_after_24_hours_resets_to_information()
    {
        var settings = new AppSettings { LogLevel = "debug", DebugUntil = Now };

        var action = LogLevelRule.Evaluate(settings, Now);
        LogLevelRule.Apply(settings, action, Now);

        Assert.Equal(LogLevelRule.Action.ResetToInformation, action);
        Assert.Equal("information", settings.LogLevel);
        Assert.Null(settings.DebugUntil);
    }
}
