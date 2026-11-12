namespace OutlookMcp.Core.Stores;

/// <summary>Changing mail operations of one adapter. Only the tool gate calls these (permissions spec).</summary>
public interface IMailWriter
{
    /// <summary>Creates a draft (or reply draft) and returns its id. Never sends.</summary>
    Task<string> CreateDraftAsync(MailDraft draft, CancellationToken cancellationToken);

    /// <summary>Adds and removes categories; returns the categories afterwards.</summary>
    Task<IReadOnlyList<string>> SetCategoriesAsync(string id, IReadOnlyList<string> add, IReadOnlyList<string> remove, CancellationToken cancellationToken);

    Task SetFollowUpAsync(string id, FollowUp flag, CancellationToken cancellationToken);

    Task ClearFollowUpAsync(string id, CancellationToken cancellationToken);

    /// <summary>Sends a new mail from an own account (spec section 4).</summary>
    Task<SentInfo> SendAsync(MailDraft mail, CancellationToken cancellationToken);

    /// <summary>Sends a reply to <paramref name="id"/>; <paramref name="bodyHtml"/> goes above the history.</summary>
    Task<SentInfo> ReplyAsync(string id, string bodyHtml, bool replyAll, CancellationToken cancellationToken);

    /// <summary>Moves the mail to Deleted Items.</summary>
    Task DeleteAsync(string id, CancellationToken cancellationToken);
}

public interface ICalendarWriter
{
    Task<string> CreateAsync(AppointmentDraft appointment, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> SetCategoriesAsync(string id, IReadOnlyList<string> add, IReadOnlyList<string> remove, CancellationToken cancellationToken);

    /// <summary>Changes fields; for meetings the organizer's update is sent to the attendees.</summary>
    Task UpdateAsync(string id, AppointmentChange change, CancellationToken cancellationToken);

    /// <summary>Organizer: sends the cancellation and removes the meeting.</summary>
    Task CancelAsync(string id, string? message, CancellationToken cancellationToken);

    /// <summary>Attendee: declines, optionally with a response to the organizer.</summary>
    Task DeclineAsync(string id, string? message, bool sendResponse, CancellationToken cancellationToken);

    Task DeleteAsync(string id, CancellationToken cancellationToken);
}
