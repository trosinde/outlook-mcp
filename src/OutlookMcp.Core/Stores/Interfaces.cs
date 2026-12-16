namespace OutlookMcp.Core.Stores;

/// <summary>Mail access of one adapter. Failures are reported as <see cref="OutlookException"/>.</summary>
public interface IMailStore
{
    Task<IReadOnlyList<MailAccount>> ListAccountsAsync(CancellationToken cancellationToken);

    Task<Page<MailSummary>> ListAsync(MailQuery query, CancellationToken cancellationToken);

    Task<MailMessage> GetAsync(string id, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the attachments of mail <paramref name="id"/> to the given paths. Core has checked every path; the adapter writes
    /// nowhere else and changes nothing on the mail.
    /// </summary>
    Task SaveAttachmentsAsync(string id, IReadOnlyList<AttachmentTarget> targets, CancellationToken cancellationToken);
}

public interface ICategoryStore
{
    /// <summary>
    /// Master list of the account plus categories found only on mails of <paramref name="folder"/>
    /// (default inbox); counts refer to the same folder.
    /// </summary>
    Task<IReadOnlyList<Category>> ListAsync(string? accountId, string? folder, bool includeCounts, CancellationToken cancellationToken);
}

public interface ICalendarStore
{
    Task<Page<CalendarItemSummary>> ListAsync(CalendarQuery query, CancellationToken cancellationToken);

    Task<CalendarItem> GetAsync(string id, CancellationToken cancellationToken);

    Task<IReadOnlyList<AttendeeAvailability>> GetAvailabilityAsync(AvailabilityQuery query, CancellationToken cancellationToken);
}

/// <summary>Outlook health (outlook-adapter spec, design D8). Checked read-only; never starts Outlook.</summary>
public enum AdapterState
{
    Ready,

    /// <summary>No classic Outlook is registered on this computer.</summary>
    NotInstalled,

    /// <summary>Classic Outlook is installed but not running for this user.</summary>
    NotRunning,

    /// <summary>Only the new Outlook (olk.exe) runs; it has no programming interface.</summary>
    NewOutlookOnly,

    /// <summary>Outlook runs, but no profile with a store is open.</summary>
    NoProfile,

    /// <summary>Outlook shows its security prompt for programmatic access.</summary>
    SecurityPrompt,

    /// <summary>Outlook runs but did not answer (busy, dialog open, rights differ).</summary>
    Unreachable,
}

/// <param name="ErrorCode">Code from <see cref="ErrorCodes"/> when not ready.</param>
public sealed record AdapterStatus(AdapterState State, string? ErrorCode = null, string? Message = null)
{
    public static AdapterStatus Ready { get; } = new(AdapterState.Ready);

    /// <summary>Maps the error of a failed call to the health state it shows.</summary>
    public static AdapterStatus FromError(string code, string? message) => new(code switch
    {
        ErrorCodes.OutlookNotRunning => AdapterState.NotRunning,
        ErrorCodes.NewOutlookUnsupported => AdapterState.NewOutlookOnly,
        ErrorCodes.SecurityPrompt => AdapterState.SecurityPrompt,
        _ => AdapterState.Unreachable,
    }, code, message);
}

[Flags]
public enum AdapterCapabilities
{
    None = 0,
    ReadMail = 1,
    ReadCategories = 2,
    ReadCalendar = 4,
    FreeBusy = 8,
    WriteMail = 16,
    SendMail = 32,
    WriteCalendar = 64,
    SendCalendar = 128,

    AllRead = ReadMail | ReadCategories | ReadCalendar | FreeBusy,
    All = AllRead | WriteMail | SendMail | WriteCalendar | SendCalendar,
}

/// <summary>One exchangeable Outlook connection (strategy, spec section 3).</summary>
public interface IOutlookAdapter : IAsyncDisposable
{
    string Name { get; }

    AdapterCapabilities Capabilities { get; }

    IMailStore Mail { get; }

    ICategoryStore Categories { get; }

    ICalendarStore Calendar { get; }

    IMailWriter MailWriter { get; }

    ICalendarWriter CalendarWriter { get; }

    Task<AdapterStatus> GetStatusAsync(CancellationToken cancellationToken);
}

/// <summary>Entry point an adapter assembly exposes; the manager finds it by reflection (decision 0009).</summary>
public interface IOutlookAdapterFactory
{
    IOutlookAdapter Create(AdapterContext context);
}

public sealed record AdapterContext(Microsoft.Extensions.Logging.ILoggerFactory LoggerFactory, TimeProvider Time);
