namespace OutlookMcp.Core.Stores;

// Requests for the changing operations. Bodies arrive as HTML already (converted from Markdown in Core).

public sealed record MailDraft
{
    public string? AccountId { get; init; }

    public IReadOnlyList<string> To { get; init; } = [];

    public IReadOnlyList<string> Cc { get; init; } = [];

    public IReadOnlyList<string> Bcc { get; init; } = [];

    public string? Subject { get; init; }

    public string BodyHtml { get; init; } = string.Empty;

    /// <summary>Draft as reply to this mail: recipients, "AW:" subject and history come from it.</summary>
    public string? ReplyToId { get; init; }

    public bool ReplyAll { get; init; }
}

public enum FollowUpKind
{
    Today,
    Tomorrow,
    ThisWeek,
    NextWeek,
    NoDate,
    Date,
}

public sealed record FollowUp(FollowUpKind Kind, DateOnly? Due = null);

public enum MeetingMode
{
    /// <summary>Own appointment without attendees.</summary>
    Appointment,

    /// <summary>Meeting with attendees, saved but not sent.</summary>
    Draft,

    /// <summary>Meeting with attendees, invitations sent.</summary>
    Send,
}

public sealed record AppointmentDraft
{
    public string? AccountId { get; init; }

    public string? Calendar { get; init; }

    public required string Subject { get; init; }

    public required DateTimeOffset Start { get; init; }

    public required DateTimeOffset End { get; init; }

    public bool AllDay { get; init; }

    public string? Location { get; init; }

    /// <summary>Plain text: Outlook stores appointment bodies without HTML (decision 0017).</summary>
    public string Body { get; init; } = string.Empty;

    public BusyStatus BusyStatus { get; init; } = BusyStatus.Busy;

    public IReadOnlyList<string> Categories { get; init; } = [];

    public int? ReminderMinutes { get; init; }

    public IReadOnlyList<string> Required { get; init; } = [];

    public IReadOnlyList<string> Optional { get; init; } = [];

    public MeetingMode Mode { get; init; } = MeetingMode.Appointment;
}

/// <summary>Only set fields change.</summary>
public sealed record AppointmentChange
{
    public string? Subject { get; init; }

    public DateTimeOffset? Start { get; init; }

    public DateTimeOffset? End { get; init; }

    public string? Location { get; init; }

    public string? Body { get; init; }

    public BusyStatus? BusyStatus { get; init; }

    public bool IsEmpty => Subject is null && Start is null && End is null && Location is null && Body is null && BusyStatus is null;
}

public sealed record SentInfo(string AccountId, string? From);
