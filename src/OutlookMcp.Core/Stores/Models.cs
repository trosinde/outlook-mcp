namespace OutlookMcp.Core.Stores;

// Adapter-neutral models (spec section 3): no COM types, no EntryID, no Outlook enums.
// Every Id is an opaque string chosen by the adapter.

public enum AccountKind
{
    /// <summary>Own Exchange or Microsoft 365 mailbox; can send.</summary>
    Exchange,

    /// <summary>Local data file; read-only for sending.</summary>
    DataFile,

    /// <summary>Mailbox of another person shared with the user; hidden by default.</summary>
    Shared,

    /// <summary>IMAP, POP and other stores.</summary>
    Other,
}

/// <param name="Owner">First and last name of the mailbox owner from the directory (Exchange); null when unknown.</param>
public sealed record MailAccount(string Id, string DisplayName, string? EmailAddress, AccountKind Kind, bool IsDefault, PersonName? Owner = null);

/// <summary>First and last name as the directory keeps them (Exchange address book), not guessed from a display name.</summary>
public sealed record PersonName(string? First, string? Last)
{
    public bool HasFirst => !string.IsNullOrWhiteSpace(First);
}

public sealed record MailAddress(string? Name, string? Address);

public enum MailSort
{
    ReceivedDescending,
    ReceivedAscending,
}

public sealed record MailQuery
{
    public string? AccountId { get; init; }

    /// <summary>Well-known name (inbox, sent, drafts, deleted, junk, outbox) or path "A/B" below the top folder.</summary>
    public string Folder { get; init; } = "inbox";

    public string? Category { get; init; }

    public bool UnreadOnly { get; init; }

    public DateTimeOffset? ReceivedFrom { get; init; }

    public DateTimeOffset? ReceivedUntil { get; init; }

    public string? SubjectContains { get; init; }

    public string? FromContains { get; init; }

    public MailSort Sort { get; init; } = MailSort.ReceivedDescending;

    public int Limit { get; init; } = Limits.Default;

    public int Offset { get; init; }
}

/// <param name="ConversationId">Outlook's conversation id; replies in the same thread share it. Null when the item has none.</param>
/// <param name="LastModified">Last change of the item, including the read flag and categories.</param>
public sealed record MailSummary(
    string Id,
    string AccountId,
    string? Subject,
    MailAddress? From,
    DateTimeOffset? Received,
    bool IsRead,
    IReadOnlyList<string> Categories,
    bool HasAttachments,
    string? ConversationId = null,
    DateTimeOffset? LastModified = null);

public enum BodyFormat
{
    Text,
    Html,
}

public sealed record MailAttachment(string Name, long Size);

/// <summary>One attachment to save: its position in <see cref="MailMessage.Attachments"/> and the full file path Core chose.</summary>
public sealed record AttachmentTarget(int Index, string Path);

public sealed record MailMessage(
    MailSummary Summary,
    IReadOnlyList<MailAddress> To,
    IReadOnlyList<MailAddress> Cc,
    string Body,
    BodyFormat BodyFormat,
    IReadOnlyList<MailAttachment> Attachments,
    string? ConversationTopic,
    string Importance);

public sealed record Page<T>(IReadOnlyList<T> Items, bool HasMore);

public sealed record Category(string Name, string Color, string? ShortcutKey, bool InMasterList, int? InboxCount);

public sealed record CalendarQuery
{
    public string? AccountId { get; init; }

    /// <summary>Path of a calendar folder below the top folder; null = the account's default calendar.</summary>
    public string? Calendar { get; init; }

    public required DateTimeOffset Start { get; init; }

    public required DateTimeOffset End { get; init; }

    public int Limit { get; init; } = Limits.Default;

    public int Offset { get; init; }
}

public enum BusyStatus
{
    Free,
    Tentative,
    Busy,
    OutOfOffice,
    WorkingElsewhere,
}

public sealed record CalendarItemSummary(
    string Id,
    string AccountId,
    string? Subject,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool AllDay,
    string? Location,
    string? Organizer,
    bool IsMeeting,
    bool IsRecurring,
    BusyStatus BusyStatus,
    IReadOnlyList<string> Categories);

public enum AttendeeType
{
    Required,
    Optional,
    Resource,
}

public enum AttendeeResponse
{
    None,
    Organizer,
    Tentative,
    Accepted,
    Declined,
    NotResponded,
}

public sealed record Attendee(string? Name, string? Address, AttendeeType Type, AttendeeResponse Response);

/// <param name="UserIsOrganizer">False for meetings the user was invited to.</param>
/// <param name="MyResponse">The user's own answer to an invitation; <see cref="AttendeeResponse.Organizer"/> for own items.</param>
public sealed record CalendarItem(
    CalendarItemSummary Summary,
    IReadOnlyList<Attendee> Attendees,
    string Body,
    BodyFormat BodyFormat,
    bool UserIsOrganizer = true,
    AttendeeResponse MyResponse = AttendeeResponse.Organizer,
    PersonName? OrganizerName = null,
    bool IsCanceled = false)
{
    /// <summary>Other people are notified or lose the meeting when this item changes (calendar-tools spec).</summary>
    public bool OthersAffected =>
        Summary.IsMeeting && (!UserIsOrganizer || Attendees.Any(a => a.Response != AttendeeResponse.Organizer));
}

public sealed record AvailabilityQuery(IReadOnlyList<string> Attendees, DateTimeOffset Start, DateTimeOffset End, TimeSpan Interval);

public sealed record BusySlot(DateTimeOffset Start, DateTimeOffset End, BusyStatus Status);

/// <param name="Resolved">False when Outlook could not resolve the address; Busy is then empty.</param>
public sealed record AttendeeAvailability(string Attendee, bool Resolved, IReadOnlyList<BusySlot> Busy);
