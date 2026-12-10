using System.Text.Json;
using System.Text.Json.Serialization;

namespace OutlookMcp.Core.Configuration;

/// <summary>Modes of the vacation helper (vacation-decline spec, design D4).</summary>
public enum VacationMode
{
    Off,
    ReportOnly,
    Ask,
    Automatic,
}

public enum VacationRuleKind
{
    /// <summary>An Outlook category name on the appointment (exact, case-insensitive).</summary>
    Category,

    /// <summary>A text contained in subject or body (case-insensitive).</summary>
    Tag,
}

/// <summary>One rule that marks an own appointment as vacation (design D2).</summary>
public sealed class VacationRule
{
    public VacationRuleKind Kind { get; set; } = VacationRuleKind.Category;

    public string Value { get; set; } = string.Empty;

    public bool AllDayOnly { get; set; }

    public bool OutOfOfficeOnly { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    public static VacationRule DefaultRule() => new() { Kind = VacationRuleKind.Category, Value = "Ferien" };
}

/// <summary>Section vacation_decline of settings.json (configuration spec). A missing section means the defaults.</summary>
public sealed class VacationDeclineSettings
{
    public const int DefaultLookAheadDays = 90;
    public const int DefaultIntervalMinutes = 15;

    public VacationMode Mode { get; set; } = VacationMode.Off;

    /// <summary>Mode the tray switch turns on again; never Off.</summary>
    public VacationMode? LastActiveMode { get; set; }

    public List<VacationRule> Rules { get; set; } = [VacationRule.DefaultRule()];

    public int LookAheadDays { get; set; } = DefaultLookAheadDays;

    public int IntervalMinutes { get; set; } = DefaultIntervalMinutes;

    /// <summary>Null = the default template (<see cref="Vacation.DeclineTemplate.Default"/>).</summary>
    public string? Template { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>7 to 366 days (design D3).</summary>
    [JsonIgnore]
    public TimeSpan LookAhead => TimeSpan.FromDays(Math.Clamp(LookAheadDays, 7, 366));

    /// <summary>5 to 240 minutes (design D7).</summary>
    [JsonIgnore]
    public TimeSpan Interval => TimeSpan.FromMinutes(Math.Clamp(IntervalMinutes, 5, 240));

    [JsonIgnore]
    public string EffectiveTemplate => string.IsNullOrWhiteSpace(Template) ? Vacation.DeclineTemplate.Default : Template;

    [JsonIgnore]
    public bool UsesDefaultTemplate => string.IsNullOrWhiteSpace(Template) || Vacation.DeclineTemplate.IsDefault(Template);

    /// <summary>Read only switches every mode except Off to Report only (design D4).</summary>
    public VacationMode EffectiveMode(bool readOnly) => Mode == VacationMode.Off ? VacationMode.Off : readOnly ? VacationMode.ReportOnly : Mode;
}
