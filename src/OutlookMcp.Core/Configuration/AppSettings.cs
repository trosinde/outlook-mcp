using System.Text.Json;
using System.Text.Json.Serialization;
using OutlookMcp.Core.Policy;

namespace OutlookMcp.Core.Configuration;

/// <summary>
/// Content of %APPDATA%\OutlookMcp\settings.json (spec section 7, decision 0016).
/// Unknown keys are kept in <see cref="Extra"/> so a newer version's values survive a save.
/// </summary>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 3;
    public const int DefaultApprovalTimeoutSeconds = 120;
    public const int DefaultAuditRetentionDays = 30;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public RightsSettings Rights { get; set; } = new();

    /// <summary>"Nur lesen": blocks every changing tool (spec section 5).</summary>
    public bool ReadOnly { get; set; }

    public int ApprovalTimeoutSeconds { get; set; } = DefaultApprovalTimeoutSeconds;

    /// <summary>Visibility switches per account id; accounts not listed follow the default rule.</summary>
    public Dictionary<string, AccountSettings> Accounts { get; set; } = [];

    /// <summary>Account id used when a tool gets no account (Accounts page); null = Outlook's default account.</summary>
    public string? DefaultAccount { get; set; }

    public string Adapter { get; set; } = "com";

    public int AuditRetentionDays { get; set; } = DefaultAuditRetentionDays;

    /// <summary>information, warning or debug. Debug falls back to information after 24 h (spec section 7).</summary>
    public string LogLevel { get; set; } = "information";

    public DateTimeOffset? DebugUntil { get; set; }

    /// <summary>Vacation helper (schema 2); missing in older files means Off with the default rule and template.</summary>
    public VacationDeclineSettings VacationDecline { get; set; } = new();

    /// <summary>
    /// «Allowed attachment folders» (schema 3): absolute local folders outlook_mail_save_attachments may write to, with their
    /// subfolders. Empty = the tool writes nothing.
    /// </summary>
    public List<string> AllowedAttachmentFolders { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    public TimeSpan ApprovalTimeout => TimeSpan.FromSeconds(Math.Clamp(ApprovalTimeoutSeconds, 10, 3600));
}

public sealed class RightsSettings
{
    /// <summary>Level per group; missing groups use the spec default.</summary>
    public Dictionary<ToolGroup, RightLevel> Groups { get; set; } = [];

    /// <summary>Optional level per tool, overriding its group. A new file starts with the catalog's per-tool defaults.</summary>
    public Dictionary<string, RightLevel> Tools { get; set; } = new(ToolInfos.DefaultOverrides);

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class AccountSettings
{
    public bool? Mail { get; set; }

    public bool? Calendar { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}
