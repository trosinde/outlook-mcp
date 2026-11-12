using Microsoft.Win32;
using OutlookMcp.Core.Autostart;

namespace OutlookMcp.Manager.Platform;

/// <summary>Autostart values under HKCU only; never HKLM (R5, decision 0007).</summary>
internal sealed class RegistryAutostartStore(string keyPath = RegistryAutostartStore.RunKey) : IAutostartStore
{
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public string? Read(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath);
        return key?.GetValue(name) as string;
    }

    public void Write(string name, string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
        key.SetValue(name, value, RegistryValueKind.String);
    }

    public void Delete(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }
}
