namespace OutlookMcp.Core.Policy;

public enum RightLevel
{
    Allowed,
    Ask,
    Blocked,
}

/// <summary>Groups as on the UI template's page "Tools &amp; permissions" (decision 0013).</summary>
public enum ToolGroup
{
    MailRead,
    MailChange,
    MailSend,
    MailDelete,
    CalendarRead,
    CalendarChange,
    CalendarSend,
    CalendarDelete,
}

/// <param name="Changes">True for every tool that changes something in Outlook; read-only blocks these.</param>
/// <param name="DefaultOverride">Level a new or migrated settings file stores for this tool alone; null = same as its group.</param>
public sealed record ToolInfo(string Name, ToolGroup Group, bool Changes, RightLevel? DefaultOverride = null);

/// <summary>The 25 tools of spec section 4 with their group. Names never change (R12).</summary>
public static class ToolInfos
{
    public static IReadOnlyList<ToolInfo> All { get; } =
    [
        new("outlook_mail_list_accounts", ToolGroup.MailRead, false),
        new("outlook_mail_list", ToolGroup.MailRead, false),
        new("outlook_mail_list_categories", ToolGroup.MailRead, false),
        new("outlook_mail_get", ToolGroup.MailRead, false),
        new(SaveAttachments, ToolGroup.MailRead, false, RightLevel.Ask), // writes files to disk: asks until the owner allows it
        new("outlook_mail_create_draft", ToolGroup.MailChange, true),
        new("outlook_mail_set_category", ToolGroup.MailChange, true),
        new("outlook_mail_set_followup", ToolGroup.MailChange, true),
        new("outlook_mail_clear_followup", ToolGroup.MailChange, true),
        new("outlook_mail_send", ToolGroup.MailSend, true),
        new("outlook_mail_reply", ToolGroup.MailSend, true),
        new("outlook_mail_delete", ToolGroup.MailDelete, true),
        new("outlook_calendar_list", ToolGroup.CalendarRead, false),
        new("outlook_calendar_get", ToolGroup.CalendarRead, false),
        new("outlook_calendar_check_availability", ToolGroup.CalendarRead, false),
        new("outlook_calendar_suggest_alternative", ToolGroup.CalendarRead, false),
        new("outlook_calendar_create", ToolGroup.CalendarChange, true),
        new("outlook_calendar_create_draft_meeting", ToolGroup.CalendarChange, true),
        new("outlook_calendar_set_category", ToolGroup.CalendarChange, true),
        new("outlook_calendar_update", ToolGroup.CalendarChange, true),
        new("outlook_calendar_create_meeting", ToolGroup.CalendarSend, true),
        new("outlook_calendar_cancel", ToolGroup.CalendarSend, true),
        new("outlook_calendar_decline", ToolGroup.CalendarSend, true),
        new("outlook_calendar_delete", ToolGroup.CalendarDelete, true),
        new("outlook_calendar_delete_safe", ToolGroup.CalendarDelete, true),
    ];

    private static readonly Dictionary<string, ToolInfo> ByName = All.ToDictionary(t => t.Name, StringComparer.Ordinal);

    public static ToolInfo Get(string name) =>
        ByName.TryGetValue(name, out var info) ? info : throw new ArgumentException($"Unknown tool '{name}'.", nameof(name));

    public static bool TryGet(string name, out ToolInfo info) => ByName.TryGetValue(name, out info!);

    /// <summary>Defaults of spec section 4: reading, drafting and marking allowed; sending and deleting ask.</summary>
    public static RightLevel DefaultLevel(ToolGroup group) => group switch
    {
        ToolGroup.MailSend or ToolGroup.MailDelete or ToolGroup.CalendarSend or ToolGroup.CalendarDelete => RightLevel.Ask,
        _ => RightLevel.Allowed,
    };

    public const string SaveAttachments = "outlook_mail_save_attachments";

    /// <summary>Per-tool levels a fresh settings file starts with (design D4 of change mail-conversation-attachments).</summary>
    public static IEnumerable<KeyValuePair<string, RightLevel>> DefaultOverrides =>
        All.Where(t => t.DefaultOverride is not null).Select(t => KeyValuePair.Create(t.Name, t.DefaultOverride!.Value));

    /// <summary>outlook_calendar_update asks whenever other attendees are affected (spec section 4).</summary>
    public const string CalendarUpdate = "outlook_calendar_update";
}
