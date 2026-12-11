using System.IO;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Vacation;
using OutlookMcp.Manager.Approvals;
using OutlookMcp.Manager.Hosting;

namespace OutlookMcp.Manager.Vacation;

/// <summary>One decline the helper wrote to the audit log (page "Last declines").</summary>
internal sealed record RecentDecline(DateTimeOffset Time, string? Subject, string? Organizer);

/// <summary>
/// Schedules the vacation helper (design D1, D7): 30 s after start, then every interval, and right after the vacation
/// settings change or "Check now". Runs never overlap. All decisions are in <see cref="VacationDeclineRunner"/>.
/// </summary>
internal sealed partial class VacationDeclineService(
    IAdapterSource host,
    SettingsStore settings,
    SqliteVacationHandledStore store,
    SqliteAuditLog audit,
    ApprovalService approvals,
    TimeProvider time,
    ILogger<VacationDeclineService> logger) : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(30);

    private readonly Channel<bool> _trigger = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly SemaphoreSlim _running = new(1, 1);
    private string _lastSnapshot = string.Empty;
    private volatile bool _manualRequested;
    private long _lastProgressTicks;

    /// <summary>Raised on a background thread after every run and when the schedule changes.</summary>
    public event EventHandler? Changed;

    public VacationRunResult? LastResult { get; private set; }

    public DateTimeOffset? LastScan { get; private set; }

    public DateTimeOffset? NextScan { get; private set; }

    public int DeclinedToday { get; private set; }

    public bool IsScanning { get; private set; }

    /// <summary>Progress of the run in progress (null when idle); shown on the page while "Check now" runs.</summary>
    public VacationProgress? Progress { get; private set; }

    /// <summary>True when the last run was started by "Check now" (the page then reports its result).</summary>
    public bool LastRunWasManual { get; private set; }

    public TimeZoneInfo Zone { get; } = TimeZoneInfo.Local;

    /// <summary>Starts a run now (settings saved). Ignored while a run is in progress.</summary>
    public void TriggerNow() => _trigger.Writer.TryWrite(true);

    /// <summary>
    /// Page "Check now": runs at once and reports progress. In mode Off it scans and lists periods and candidates,
    /// but declines nothing.
    /// </summary>
    public void CheckNow()
    {
        _manualRequested = true;
        TriggerNow();
    }

    /// <summary>
    /// "Decline" on the page: declines one listed invitation now, in any mode (not while Read only is on).
    /// Waits for a running scan; afterwards the invitation leaves the list. Null when Outlook is not loaded.
    /// </summary>
    public async Task<VacationRunResult?> DeclineOneAsync(VacationCandidate candidate, string? text, CancellationToken cancellationToken)
    {
        if (Runner() is not { } runner)
        {
            return null;
        }

        await _running.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var result = await runner.DeclineOneAsync(settings.Current, candidate, text, cancellationToken).ConfigureAwait(false);
            if (result.Declined > 0 && LastResult is { Scan: { } scan } last)
            {
                LastResult = last with { Scan = scan with { Candidates = [.. scan.Candidates.Where(c => !Same(c, candidate))] } };
            }

            DeclinedToday = await store.CountDeclinedSinceAsync(LocalMidnight(), cancellationToken).ConfigureAwait(false);
            return result;
        }
        finally
        {
            _running.Release();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// "Offer again" on the page: forgets that the owner rejected the occurrence (sends nothing, works in Read only).
    /// Waits for a running scan; afterwards the occurrence is listed with the invitations. Null when Outlook is not loaded.
    /// </summary>
    public async Task<bool?> OfferAgainAsync(VacationCandidate candidate, CancellationToken cancellationToken)
    {
        if (Runner() is not { } runner)
        {
            return null;
        }

        await _running.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var reset = await runner.OfferAgainAsync(candidate, cancellationToken).ConfigureAwait(false);
            if (reset && LastResult is { Scan: { } scan } last)
            {
                var open = candidate with { State = null };
                LastResult = last with
                {
                    Scan = scan with
                    {
                        Rejected = [.. scan.Rejected.Where(c => !Same(c, candidate))],
                        Candidates = [.. scan.Candidates.Where(c => !Same(c, candidate)), open],
                    },
                };
            }

            return reset;
        }
        finally
        {
            _running.Release();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Tray switch: on restores the last mode (Report only the first time), off remembers it.</summary>
    public void SetEnabled(bool enabled) => settings.Update(s =>
    {
        var v = s.VacationDecline;
        if (enabled)
        {
            v.Mode = v.Mode != VacationMode.Off ? v.Mode : v.LastActiveMode ?? VacationMode.ReportOnly;
        }
        else
        {
            if (v.Mode != VacationMode.Off)
            {
                v.LastActiveMode = v.Mode;
            }

            v.Mode = VacationMode.Off;
        }
    });

    /// <summary>Text for a candidate with the current template (page preview).</summary>
    public RenderedText? Preview(VacationDeclineSettings vacation, VacationCandidate candidate) =>
        Runner() is { } runner ? runner.Render(vacation, candidate) : null;

    public async Task<IReadOnlyList<RecentDecline>> RecentDeclinesAsync(int max, CancellationToken cancellationToken)
    {
        var since = time.GetUtcNow().AddDays(-Math.Clamp(settings.Current.AuditRetentionDays, 1, 3650));
        var entries = await audit.ReadAsync(since, 1000, cancellationToken).ConfigureAwait(false);
        return [.. entries
            .Where(e => e.Client == VacationDeclineRunner.AuditClient && e.Result == "ok")
            .Take(max)
            .Select(e => Describe(e))];
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _lastSnapshot = Snapshot(settings.Current);
        settings.Changed += OnSettingsChanged;
        try
        {
            NextScan = time.GetUtcNow() + FirstDelay;
            Changed?.Invoke(this, EventArgs.Empty);
            await WaitAsync(FirstDelay, stoppingToken).ConfigureAwait(false);
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken).ConfigureAwait(false);
                var current = settings.Current.VacationDecline;
                NextScan = current.Mode == VacationMode.Off ? null : time.GetUtcNow() + current.Interval;
                Changed?.Invoke(this, EventArgs.Empty);
                await WaitAsync(current.Interval, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // stopping
        }
        finally
        {
            settings.Changed -= OnSettingsChanged;
        }
    }

    public override void Dispose()
    {
        _running.Dispose();
        base.Dispose();
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        var manual = _manualRequested;
        _manualRequested = false;
        if (Runner() is not { } runner)
        {
            // Adapter not loaded yet: say so instead of doing nothing (the page waits for an answer).
            var current = settings.Current;
            LastResult = new VacationRunResult(
                VacationRunStatus.Skipped, current.VacationDecline.EffectiveMode(current.ReadOnly), null, AdapterState.Unreachable);
            LastRunWasManual = manual;
            Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (!await _running.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        IsScanning = true;
        LastRunWasManual = manual;
        Progress = new VacationProgress(VacationScanPhase.Reading, 0, null, 0, 0);
        Changed?.Invoke(this, EventArgs.Empty);
        try
        {
            var progress = new Relay(OnProgress);
            var result = await runner.RunAsync(settings.Current, cancellationToken, progress, scanWhenOff: manual).ConfigureAwait(false);
            LastResult = result;
            if (result.Status != VacationRunStatus.Off || result.Scan is not null)
            {
                LastScan = time.GetUtcNow();
            }

            DeclinedToday = await store.CountDeclinedSinceAsync(LocalMidnight(), cancellationToken).ConfigureAwait(false);
            LogRun(logger, result.Status, result.Mode, result.Scan?.Candidates.Count ?? 0, result.Declined, result.Reported, result.Rejected, result.Failed);
        }
        catch (Exception ex) when (ex is SqliteException or IOException or OutlookException or InvalidOperationException)
        {
            LogRunFailed(logger, ex);
        }
        finally
        {
            IsScanning = false;
            Progress = null;
            _running.Release();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Keeps the latest progress; tells the UI at most every 100 ms, on a new phase and at the end of a phase.</summary>
    private void OnProgress(VacationProgress value)
    {
        var previous = Progress;
        Progress = value;
        var now = Environment.TickCount64;
        if (previous?.Phase != value.Phase || value.Done == value.Total || now - Interlocked.Read(ref _lastProgressTicks) >= 100)
        {
            Interlocked.Exchange(ref _lastProgressTicks, now);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private VacationDeclineRunner? Runner()
    {
        if (host.Adapter is not { } adapter)
        {
            return null;
        }

        var scanner = new VacationScanner(adapter, new SettingsAccountVisibility(() => settings.Current), Zone, time);
        return new VacationDeclineRunner(adapter, scanner, store, audit, approvals, Zone, time);
    }

    private async Task WaitAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var delayTask = Task.Delay(delay, time, linked.Token);
        var triggerTask = _trigger.Reader.ReadAsync(linked.Token).AsTask();
        await Task.WhenAny(delayTask, triggerTask).ConfigureAwait(false);
        await linked.CancelAsync().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Only changes of the vacation section or of Read only start a run (design D7).</summary>
    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        var snapshot = Snapshot(settings.Current);
        if (snapshot != _lastSnapshot)
        {
            _lastSnapshot = snapshot;
            TriggerNow();
        }
    }

    private static string Snapshot(AppSettings s) => s.ReadOnly + JsonSerializer.Serialize(s.VacationDecline, SettingsStore.Json);

    private DateTimeOffset LocalMidnight()
    {
        var local = TimeZoneInfo.ConvertTime(time.GetUtcNow(), Zone);
        var midnight = local.Date;
        return new DateTimeOffset(midnight, Zone.GetUtcOffset(midnight));
    }

    private static bool Same(VacationCandidate a, VacationCandidate b) => ReferenceEquals(a, b) || (a.Id == b.Id && a.Start == b.Start);

    private static RecentDecline Describe(AuditEntry entry)
    {
        try
        {
            using var json = JsonDocument.Parse(entry.Parameters);
            var root = json.RootElement;
            return new RecentDecline(entry.Time, Text(root, "subject"), Text(root, "organizer"));
        }
        catch (JsonException)
        {
            return new RecentDecline(entry.Time, null, null);
        }

        static string? Text(JsonElement root, string name) =>
            root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Vacation helper run: {Status}, mode {Mode}, {Candidates} candidates, {Declined} declined, {Reported} reported, {Rejected} rejected, {Failed} failed")]
    private static partial void LogRun(ILogger logger, VacationRunStatus status, VacationMode mode, int candidates, int declined, int reported, int rejected, int failed);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Vacation helper run failed")]
    private static partial void LogRunFailed(ILogger logger, Exception exception);

    private sealed class Relay(Action<VacationProgress> report) : IProgress<VacationProgress>
    {
        public void Report(VacationProgress value) => report(value);
    }
}
