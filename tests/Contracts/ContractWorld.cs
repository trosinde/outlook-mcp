using OutlookMcp.Core.Stores;

namespace OutlookMcp.Contracts;

/// <summary>
/// Test data every adapter fixture must create before the contract tests run (decision 0012).
/// Fake: in memory. COM: in a temporary PST that is removed afterwards.
/// </summary>
public static class ContractData
{
    public const string Category = "MCP Test Rot";
    public const string CategoryColor = "red";
    public const string OrphanCategory = "MCP Test Waise";

    /// <summary>Attachment of mail "Contract A1": file name and text.</summary>
    public const string AttachmentName = "notiz.txt";

    public const string AttachmentText = "Kontrakt Anhang";

    /// <summary>
    /// Mails in <see cref="ContractWorld.MailFolder"/>, oldest first: subject, minutes before seed time, read, category.
    /// Minutes, because Outlook stamps the received time itself (the COM fixture waits a minute between mails).
    /// </summary>
    public static IReadOnlyList<(string Subject, int MinutesAgo, bool IsRead, string? Category, string Body)> Mails { get; } =
    [
        ("Contract A1", 3, true, Category, "Hallo A1"),
        ("Contract A2", 2, true, Category, "Hallo A2"),
        ("Contract B1", 1, false, OrphanCategory, "Hallo B1"),
    ];

    /// <summary>Appointments in <see cref="ContractWorld.CalendarFolder"/>: subject, day offset from window start, hour, length, status.</summary>
    public static IReadOnlyList<(string Subject, int Day, int Hour, int Hours, BusyStatus Status)> Appointments { get; } =
    [
        ("Contract Termin 1", 0, 10, 1, BusyStatus.Busy),
        ("Contract Termin 2", 1, 14, 1, BusyStatus.Tentative),
    ];
}

/// <param name="SeedTime">Reference time for <see cref="ContractData.Mails"/>.</param>
/// <param name="WindowStart">Local midnight of a Monday far in the future; appointments are relative to it.</param>
public sealed record ContractWorld(
    IOutlookAdapter Adapter,
    string AccountId,
    string MailFolder,
    string CalendarFolder,
    DateTimeOffset SeedTime,
    DateTimeOffset WindowStart);
