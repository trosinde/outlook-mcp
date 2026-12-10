using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Health;

public enum TrayColor
{
    Green,
    Yellow,
    Red,
}

/// <summary>Tray colour from the Outlook health and open approvals (ui spec, design D8).</summary>
public static class OutlookHealth
{
    /// <summary>Polling interval of the manager; it never starts Outlook.</summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);

    /// <summary>Red for every state but Ready; yellow when Ready with an open approval; green otherwise.</summary>
    public static TrayColor Color(AdapterState state, bool pendingApprovals) =>
        state != AdapterState.Ready ? TrayColor.Red : pendingApprovals ? TrayColor.Yellow : TrayColor.Green;

    /// <summary>A scan of the vacation helper runs only when Outlook is ready (design D7).</summary>
    public static bool AllowsScan(AdapterState state) => state == AdapterState.Ready;
}
