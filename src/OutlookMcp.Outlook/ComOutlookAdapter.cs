using OutlookMcp.Core;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Outlook;

/// <summary>Adapter 1: classic Outlook over COM (spec section 3).</summary>
public sealed class ComOutlookAdapter : IOutlookAdapter
{
    private readonly OutlookConnection _connection;
    private readonly ComMailStore _mail;

    public ComOutlookAdapter(AdapterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _connection = new OutlookConnection(context.LoggerFactory.CreateLogger("OutlookMcp.Outlook"), context.Time);
        _mail = new ComMailStore(_connection);
        Calendar = new ComCalendarStore(_connection);
        MailWriter = new ComMailWriter(_connection);
        CalendarWriter = new ComCalendarWriter(_connection);
    }

    public string Name => "com";

    public AdapterCapabilities Capabilities => AdapterCapabilities.All;

    public IMailStore Mail => _mail;

    public ICategoryStore Categories => _mail;

    public ICalendarStore Calendar { get; }

    public IMailWriter MailWriter { get; }

    public ICalendarWriter CalendarWriter { get; }

    /// <summary>
    /// Health check (outlook-adapter spec, design D8): registry, process list and prompt detector first, so a
    /// closed or new Outlook is reported without a COM call; never starts Outlook.
    /// </summary>
    public async Task<AdapterStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        if (!OutlookConnection.IsRunning("OUTLOOK"))
        {
            if (OutlookConnection.IsRunning("olk"))
            {
                return new AdapterStatus(AdapterState.NewOutlookOnly, ErrorCodes.NewOutlookUnsupported, "Only the new Outlook is running.");
            }

            return OutlookConnection.IsInstalled()
                ? new AdapterStatus(AdapterState.NotRunning, ErrorCodes.OutlookNotRunning, "Classic Outlook is not running.")
                : new AdapterStatus(AdapterState.NotInstalled, ErrorCodes.NewOutlookUnsupported, "Classic Outlook is not installed.");
        }

        if (SecurityPromptDetector.IsShowing())
        {
            return new AdapterStatus(AdapterState.SecurityPrompt, ErrorCodes.SecurityPrompt, "Outlook is showing a security prompt.");
        }

        try
        {
            var signedIn = await _connection.RunAsync(session => (int)session.Stores.Count > 0, cancellationToken).ConfigureAwait(false);
            return signedIn ? AdapterStatus.Ready : new AdapterStatus(AdapterState.NoProfile, ErrorCodes.OutlookNotRunning, "No Outlook profile is open.");
        }
        catch (OutlookException ex)
        {
            return AdapterStatus.FromError(ex.Code, ex.Message);
        }
    }

    public ValueTask DisposeAsync()
    {
        _connection.Dispose();
        return ValueTask.CompletedTask;
    }
}

/// <summary>Entry point the manager loads by name "com" (decision 0009).</summary>
public sealed class ComAdapterFactory : IOutlookAdapterFactory
{
    public IOutlookAdapter Create(AdapterContext context) => new ComOutlookAdapter(context);
}
