using Microsoft.Win32;
using OutlookMcp.Core.Autostart;
using OutlookMcp.Manager.Platform;

namespace OutlookMcp.IntegrationTests;

/// <summary>Real HKCU, but a throw-away test key instead of the real Run key.</summary>
[Trait("Category", "Process")]
[Collection(ProcessTests.Name)]
public sealed class RegistryAutostartTests : IDisposable
{
    private readonly string _key = $@"Software\OutlookMcp.IntegrationTests\{Guid.NewGuid():N}";
    private readonly string _exe = Path.Combine(Path.GetTempPath(), "Some Folder", "OutlookMcpManager.exe");

    [Fact]
    public void Enable_writes_and_disable_removes_the_value_in_hkcu()
    {
        var autostart = new AutostartManager(new RegistryAutostartStore(_key));

        autostart.Enable(_exe);
        using (var key = Registry.CurrentUser.OpenSubKey(_key))
        {
            Assert.Equal($"\"{_exe}\" --autostart", key?.GetValue("OutlookMcpManager"));
            Assert.Equal(RegistryValueKind.String, key?.GetValueKind("OutlookMcpManager"));
        }

        Assert.Equal(AutostartState.On, autostart.GetState(_exe));

        autostart.Disable();
        Assert.Equal(AutostartState.Off, autostart.GetState(_exe));
    }

    [Fact]
    public void Disable_without_entry_and_without_key_is_harmless()
    {
        var autostart = new AutostartManager(new RegistryAutostartStore(_key));

        autostart.Disable();

        Assert.Equal(AutostartState.Off, autostart.GetState(_exe));
    }

    [Fact]
    public void Production_store_targets_the_per_user_run_key()
    {
        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Run", RegistryAutostartStore.RunKey);
    }

    public void Dispose() =>
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\OutlookMcp.IntegrationTests", throwOnMissingSubKey: false);
}
