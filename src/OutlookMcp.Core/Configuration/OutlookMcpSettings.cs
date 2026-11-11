namespace OutlookMcp.Core.Configuration;

/// <summary>
/// User settings shared by the manager and all server processes
/// (<c>%APPDATA%\OutlookMcp\settings.json</c>). Contains no secrets.
/// </summary>
public sealed record OutlookMcpSettings
{
    /// <summary>Schema version written by this build. Increase together with a migration step.</summary>
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Blocks every tool that changes, sends or deletes something.</summary>
    public bool ReadOnly { get; init; }

    /// <summary>Seconds until an unanswered approval counts as denied.</summary>
    public int ApprovalTimeoutSeconds { get; init; } = 120;

    /// <summary>Days the audit log is kept.</summary>
    public int AuditRetentionDays { get; init; } = 30;

    /// <summary>Technical log level: Information, Warning or Debug.</summary>
    public string LogLevel { get; init; } = "Information";

    /// <summary>UTC time when Debug was switched on; Debug falls back to Information after 24 h.</summary>
    public DateTimeOffset? DebugEnabledAt { get; init; }

    /// <summary>UI language: <c>de</c> or <c>en</c>.</summary>
    public string Language { get; init; } = "de";

    /// <summary>Start the manager with Windows (HKCU Run key). Off by default, offered on first start.</summary>
    public bool StartWithWindows { get; init; }

    /// <summary>Stay in the notification area on start instead of opening the window.</summary>
    public bool StartInTray { get; init; } = true;
}
