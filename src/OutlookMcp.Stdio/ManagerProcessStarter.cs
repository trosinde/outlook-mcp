using System.Diagnostics;
using OutlookMcp.Core;
using OutlookMcp.Core.Bridge;

namespace OutlookMcp.Stdio;

/// <summary>
/// Starts OutlookMcpManager.exe from the bridge's own folder. Shell execute is used on purpose:
/// the manager must not inherit the bridge's stdio handles, otherwise the MCP client would never
/// see the end of the stream when it closes (decision 0002).
/// </summary>
internal sealed class ManagerProcessStarter(string managerPath) : IManagerStarter
{
    public void Start()
    {
        if (!File.Exists(managerPath))
        {
            throw new FileNotFoundException($"{ProductInfo.ManagerExeName} not found next to {ProductInfo.BridgeExeName}.", managerPath);
        }

        var start = new ProcessStartInfo(managerPath, ProductInfo.FromBridgeSwitch)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(managerPath),
        };
        using var process = Process.Start(start);
    }
}
