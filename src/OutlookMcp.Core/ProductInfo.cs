namespace OutlookMcp.Core;

/// <summary>Fixed names shared by the manager, the bridge and the tests.</summary>
public static class ProductInfo
{
    public const string DisplayName = "Outlook MCP Manager";

    /// <summary>Folder name under %APPDATA% and %LOCALAPPDATA% (spec section 7).</summary>
    public const string FolderName = "OutlookMcp";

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
}
