namespace OutlookMcp.Core;

/// <summary>Fixed names shared by the manager, the bridge and the tests.</summary>
public static class ProductInfo
{
    public const string DisplayName = "Outlook MCP Manager";

    /// <summary>Folder name of the settings under %APPDATA% (spec section 7).</summary>
    public const string FolderName = "OutlookMcp";

    /// <summary>
    /// Folder name of audit database and logs under %LOCALAPPDATA%. Kept apart from <see cref="InstallFolderName"/>
    /// because Velopack deletes the install folder on uninstall (same layout as the other MCP servers).
    /// </summary>
    public const string DataFolderName = "OutlookMcpData";

    /// <summary>Velopack package id; the installer puts the program into %LOCALAPPDATA%\OutlookMcp.</summary>
    public const string InstallFolderName = "OutlookMcp";

    public const string ManagerExeName = "OutlookMcpManager.exe";

    public const string BridgeExeName = "OutlookMcp.exe";

    /// <summary>Server name announced to MCP clients.</summary>
    public const string McpServerName = "outlook";

    /// <summary>Value name of the autostart entry under HKCU\...\Run.</summary>
    public const string AutostartValueName = "OutlookMcpManager";

    /// <summary>Command-line switch the autostart entry passes to the manager.</summary>
    public const string AutostartSwitch = "--autostart";

    /// <summary>Command-line switch the bridge passes when it starts the manager.</summary>
    public const string FromBridgeSwitch = "--from-bridge";

    /// <summary>Tray "Restart": the new manager waits until the old one has exited.</summary>
    public const string RestartSwitch = "--restart";
}
