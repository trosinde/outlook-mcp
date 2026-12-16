using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Tools;

// Shapes of the tool answers (docs/tools.md). Times are local with offset; time_zone names the zone.

internal sealed record AddressOut(string? Name, string? Address)
{
    public static AddressOut? From(MailAddress? a) => a is null ? null : new(a.Name, a.Address);
}

internal sealed record AccountOut(string Id, string Name, string? Email, AccountKind Type, bool IsDefault);

internal sealed record MailSummaryOut(
    string Id,
    string? Subject,
    AddressOut? From,
    DateTimeOffset? Received,
    bool IsRead,
    IReadOnlyList<string> Categories,
    bool HasAttachments,
    string? ConversationId,
    DateTimeOffset? LastModified);

internal sealed record MailListOut(string Account, string Folder, IReadOnlyList<MailSummaryOut> Items, bool HasMore, string TimeZone);

internal sealed record MailOut(
    string Id,
    string? Subject,
    AddressOut? From,
    IReadOnlyList<AddressOut?> To,
    IReadOnlyList<AddressOut?> Cc,
    DateTimeOffset? Received,
    bool IsRead,
    IReadOnlyList<string> Categories,
    string Importance,
    string? ConversationTopic,
    IReadOnlyList<MailAttachment> Attachments,
    string? Body,
    bool BodyTruncated,
    string TimeZone,
    string? ConversationId,
    DateTimeOffset? LastModified);

internal sealed record CategoryOut(string Name, string Color, string? ShortcutKey, bool InMasterList, int? Count);

internal sealed record CategoryListOut(string Account, string Folder, IReadOnlyList<CategoryOut> Categories);

internal sealed record AppointmentOut(
    string Id,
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

internal sealed record AppointmentListOut(string Account, IReadOnlyList<AppointmentOut> Items, bool HasMore, string TimeZone);

internal sealed record AppointmentDetailOut(AppointmentOut Appointment, IReadOnlyList<Attendee> Attendees, string? Body, bool BodyTruncated, string TimeZone);

internal sealed record SlotOut(DateTimeOffset Start, DateTimeOffset End, BusyStatus Status);

internal sealed record AvailabilityOut(string Attendee, bool Resolved, bool FreeInWindow, IReadOnlyList<SlotOut> Busy);

internal sealed record AvailabilityListOut(DateTimeOffset Start, DateTimeOffset End, IReadOnlyList<AvailabilityOut> Attendees, string TimeZone);

internal sealed record SuggestionOut(DateTimeOffset Start, DateTimeOffset End);

internal sealed record SuggestionListOut(int DurationMinutes, IReadOnlyList<string> Attendees, IReadOnlyList<SuggestionOut> Suggestions, string TimeZone);
