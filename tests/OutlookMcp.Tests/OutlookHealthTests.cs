using OutlookMcp.Core;
using OutlookMcp.Core.Health;
using OutlookMcp.Core.Stores;
using OutlookMcp.Fake;

namespace OutlookMcp.Tests;

public sealed class OutlookHealthTests
{
    [Theory]
    [InlineData(AdapterState.Ready, false, TrayColor.Green)]
    [InlineData(AdapterState.Ready, true, TrayColor.Yellow)]
    [InlineData(AdapterState.NotRunning, false, TrayColor.Red)]
    [InlineData(AdapterState.NotRunning, true, TrayColor.Red)]
    [InlineData(AdapterState.NotInstalled, false, TrayColor.Red)]
    [InlineData(AdapterState.NewOutlookOnly, false, TrayColor.Red)]
    [InlineData(AdapterState.NoProfile, false, TrayColor.Red)]
    [InlineData(AdapterState.SecurityPrompt, true, TrayColor.Red)]
    [InlineData(AdapterState.Unreachable, false, TrayColor.Red)]
    public void Tray_is_red_unless_ready(AdapterState state, bool pending, TrayColor expected)
    {
        Assert.Equal(expected, OutlookHealth.Color(state, pending));
    }

    [Theory]
    [InlineData(ErrorCodes.OutlookNotRunning, AdapterState.NotRunning)]
    [InlineData(ErrorCodes.NewOutlookUnsupported, AdapterState.NewOutlookOnly)]
    [InlineData(ErrorCodes.SecurityPrompt, AdapterState.SecurityPrompt)]
    [InlineData(ErrorCodes.OutlookBusy, AdapterState.Unreachable)]
    public void Errors_map_to_health_states(string code, AdapterState expected)
    {
        var status = AdapterStatus.FromError(code, "x");

        Assert.Equal(expected, status.State);
        Assert.Equal(code, status.ErrorCode);
    }

    [Fact]
    public void Only_ready_allows_a_scan()
    {
        Assert.True(OutlookHealth.AllowsScan(AdapterState.Ready));
        Assert.All(Enum.GetValues<AdapterState>().Where(s => s != AdapterState.Ready), s => Assert.False(OutlookHealth.AllowsScan(s)));
    }

    [Theory]
    [InlineData(AdapterState.NewOutlookOnly)]
    [InlineData(AdapterState.SecurityPrompt)]
    [InlineData(AdapterState.NotInstalled)]
    public async Task Fake_adapter_reports_the_state_it_is_given(AdapterState state)
    {
        var adapter = new FakeOutlookAdapter(new FakeWorld { State = state });

        var status = await adapter.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.Equal(state, status.State);
    }

    [Fact]
    public async Task Fake_adapter_failing_with_not_running_reports_not_running()
    {
        var adapter = new FakeOutlookAdapter(new FakeWorld { FailWith = ErrorCodes.OutlookNotRunning });

        var status = await adapter.GetStatusAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AdapterState.NotRunning, status.State);
    }
}
