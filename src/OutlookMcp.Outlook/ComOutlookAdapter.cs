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

    public async Task<AdapterStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        try
        {
            var signedIn = await _connection.RunAsync(session => (int)session.Stores.Count > 0, cancellationToken).ConfigureAwait(false);
            return signedIn ? AdapterStatus.Ready : new AdapterStatus(AdapterState.NotSignedIn, ErrorCodes.OutlookNotRunning, "No Outlook profile is open.");
        }
        catch (OutlookException ex)
        {
            return new AdapterStatus(AdapterState.Unreachable, ex.Code, ex.Message);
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
