using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging.Abstractions;
using OutlookMcp.Contracts;
using OutlookMcp.Core.Stores;
using OutlookMcp.Outlook;

namespace OutlookMcp.IntegrationTests;

/// <summary>
/// Real classic Outlook (category Outlook, local only). The test data lives in a temporary PST that is
/// added to the profile, filled, and removed again; the user's mailbox is not touched (decision 0012).
/// </summary>
public sealed class ComContractFixture : IAsyncLifetime
{
    private const string MessageFlags = "http://schemas.microsoft.com/mapi/proptag/0x0E070003";
    private const string DeliveryTime = "http://schemas.microsoft.com/mapi/proptag/0x0E060040";

    private readonly string _pst = Path.Combine(Path.GetTempPath(), $"outlook-mcp-contract-{Guid.NewGuid():N}.pst");
    private dynamic? _application;
    private dynamic? _session;
    private dynamic? _store;
    private bool _categoryAdded;

    public ContractWorld World { get; private set; } = null!;

    public ComOutlookAdapter Adapter { get; } = new(new AdapterContext(NullLoggerFactory.Instance, TimeProvider.System));

    public async ValueTask InitializeAsync()
    {
        if (Process.GetProcessesByName("OUTLOOK").Length == 0)
        {
            throw new InvalidOperationException("Classic Outlook must be running for tests of category Outlook.");
        }

        try
        {
            Seed();
        }
        catch
        {
            // xUnit does not dispose a fixture whose initialisation failed: never leave the PST in the profile.
            await DisposeAsync();
            throw;
        }
    }

    private void Seed()
    {
        _application = Activator.CreateInstance(Type.GetTypeFromProgID("Outlook.Application")!)!;
        _session = _application.GetNamespace("MAPI");
        _session.AddStoreEx(_pst, 2); // olStoreUnicode
        _store = FindStore(_session, _pst);
        dynamic root = _store.GetRootFolder();
        dynamic contract = root.Folders.Add("Contract");
        dynamic mails = contract.Folders.Add("Mails", 6); // mail folder
        dynamic calendar = contract.Folders.Add("Kalender", 9); // calendar folder
        // For PST files Outlook keeps the master category list in the default mailbox. The test category
        // therefore lives there for the duration of the tests and is always removed afterwards.
        _categoryAdded = true;
        if (!HasCategory(_session, ContractData.Category))
        {
            _session.Categories.Add(ContractData.Category, 1); // olCategoryColorRed
        }

        // Unsent mails with a delivery time: lists sort and filter on it (urn:schemas:httpmail:datereceived).
        // Both properties can only be set before the first save. If Outlook does not trust programmatic access,
        // it asks or refuses here; the fixture then removes everything again.
        var seed = DateTimeOffset.UtcNow;
        seed = seed.AddTicks(-(seed.Ticks % TimeSpan.TicksPerSecond));
        foreach (var (subject, minutesAgo, isRead, category, body) in ContractData.Mails)
        {
            dynamic mail = mails.Items.Add("IPM.Note");
            mail.Subject = subject;
            mail.HTMLBody = $"<html><body><p>{body}</p></body></html>";
            mail.Categories = category ?? string.Empty;
            dynamic accessor = mail.PropertyAccessor;
            accessor.SetProperty(MessageFlags, isRead ? 1 : 0); // received, not a draft; read bit
            accessor.SetProperty(DeliveryTime, seed.AddMinutes(-minutesAgo).UtcDateTime);
            mail.Save();
        }

        var monday = new DateTime(2099, 1, 5, 0, 0, 0, DateTimeKind.Unspecified);
        var window = new DateTimeOffset(monday, TimeZoneInfo.Local.GetUtcOffset(monday));
        foreach (var (subject, day, hour, hours, status) in ContractData.Appointments)
        {
            dynamic appointment = calendar.Items.Add("IPM.Appointment");
            appointment.Subject = subject;
            // Local times: setting StartUTC on a new item is rejected by Outlook (E_INVALIDARG).
            appointment.Start = TimeZoneInfo.ConvertTime(window.AddDays(day).AddHours(hour), TimeZoneInfo.Local).DateTime;
            appointment.End = TimeZoneInfo.ConvertTime(window.AddDays(day).AddHours(hour + hours), TimeZoneInfo.Local).DateTime;
            appointment.BusyStatus = status == BusyStatus.Tentative ? 1 : 2;
            appointment.Save();
        }

        World = new ContractWorld(Adapter, "s1:" + (string)_store.StoreID, "Contract/Mails", "Contract/Kalender", seed, window);
    }

    public async ValueTask DisposeAsync()
    {
        await Adapter.DisposeAsync();
        if (_session is not null && _categoryAdded)
        {
            dynamic session = _session;
            if ((bool)HasCategory(session, ContractData.Category))
            {
                session.Categories.Remove(ContractData.Category);
            }

            _categoryAdded = false;
        }

        if (_session is not null && _store is not null)
        {
            _session.RemoveStore(_store.GetRootFolder());
            _store = null;
        }

        foreach (var com in new object?[] { _store, _session, _application })
        {
            if (com is not null)
            {
                Marshal.FinalReleaseComObject(com);
            }
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        for (var attempt = 0; attempt < 20 && File.Exists(_pst); attempt++)
        {
            try
            {
                File.Delete(_pst);
            }
            catch (IOException)
            {
                await Task.Delay(500); // Outlook releases the file shortly after RemoveStore
            }
        }
    }

    private static bool HasCategory(dynamic session, string name)
    {
        dynamic categories = session.Categories;
        for (var i = 1; i <= (int)categories.Count; i++)
        {
            if (string.Equals((string)categories.Item(i).Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static dynamic FindStore(dynamic session, string path)
    {
        dynamic stores = session.Stores;
        for (var i = 1; i <= (int)stores.Count; i++)
        {
            dynamic store = stores.Item(i);
            try
            {
                if (string.Equals((string)store.FilePath, path, StringComparison.OrdinalIgnoreCase))
                {
                    return store;
                }
            }
            catch (COMException)
            {
                // stores without file path
            }
        }

        throw new InvalidOperationException("Temporary PST not found in the profile.");
    }
}

/// <summary>The COM adapter against the shared contract.</summary>
[Trait("Category", "Outlook")]
public sealed class ComContractTests(ComContractFixture fixture) : StoreContractTests(fixture.World), IClassFixture<ComContractFixture>
{
    [Fact]
    public async Task Test_store_is_a_visible_data_file()
    {
        var account = (await fixture.Adapter.Mail.ListAccountsAsync(TestContext.Current.CancellationToken)).Single(a => a.Id == fixture.World.AccountId);

        Assert.Equal(AccountKind.DataFile, account.Kind);
        Assert.True(new AccountVisibility().IsMailVisible(account));
    }
}

/// <summary>Read-only checks against the user's real default mailbox (category Outlook, local only).</summary>
[Trait("Category", "Outlook")]
public sealed class ComMailboxTests : IAsyncDisposable
{
    private readonly ComOutlookAdapter _adapter = new(new AdapterContext(NullLoggerFactory.Instance, TimeProvider.System));

    [Fact]
    public async Task Fifty_inbox_mails_in_under_three_seconds()
    {
        var ct = TestContext.Current.CancellationToken;
        await _adapter.Mail.ListAccountsAsync(ct); // connect first; the criterion is about the list itself

        var watch = Stopwatch.StartNew();
        var page = await _adapter.Mail.ListAsync(new MailQuery { Limit = 50 }, ct);
        watch.Stop();

        TestContext.Current.SendDiagnosticMessage($"50 of inbox: {page.Items.Count} items in {watch.ElapsedMilliseconds} ms");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"took {watch.ElapsedMilliseconds} ms");
        Assert.All(page.Items, m => Assert.NotNull(m.Received));
    }

    [Fact]
    public async Task Default_account_and_status_are_ready()
    {
        var ct = TestContext.Current.CancellationToken;

        var accounts = await _adapter.Mail.ListAccountsAsync(ct);
        var status = await _adapter.GetStatusAsync(ct);

        Assert.Single(accounts, a => a.IsDefault);
        Assert.Equal(AdapterState.Ready, status.State);
    }

    [Fact]
    public async Task Next_week_of_the_default_calendar_can_be_read()
    {
        var ct = TestContext.Current.CancellationToken;
        var now = DateTimeOffset.Now;

        var page = await _adapter.Calendar.ListAsync(new CalendarQuery { Start = now, End = now.AddDays(7) }, ct);

        Assert.All(page.Items, a => Assert.True(a.End > now && a.Start < now.AddDays(7)));
        if (page.Items.Count > 0)
        {
            var item = await _adapter.Calendar.GetAsync(page.Items[0].Id, ct);
            Assert.Equal(page.Items[0].Start, item.Summary.Start);
        }
    }

    public ValueTask DisposeAsync() => _adapter.DisposeAsync();
}
