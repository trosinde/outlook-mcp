using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Vacation;
using OutlookMcp.Manager.Approvals;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Resources;

namespace OutlookMcp.Manager.Vacation;

internal sealed record Choice<T>(T Value, string Label);

/// <summary>One rule row on the page.</summary>
internal sealed partial class RuleRow : ObservableObject
{
    [ObservableProperty]
    public partial VacationRuleKind Kind { get; set; }

    [ObservableProperty]
    public partial string Value { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool AllDayOnly { get; set; }

    [ObservableProperty]
    public partial bool OutOfOfficeOnly { get; set; }

    public static RuleRow From(VacationRule rule) =>
        new() { Kind = rule.Kind, Value = rule.Value, AllDayOnly = rule.AllDayOnly, OutOfOfficeOnly = rule.OutOfOfficeOnly };

    public VacationRule ToRule() => new() { Kind = Kind, Value = Value.Trim(), AllDayOnly = AllDayOnly, OutOfOfficeOnly = OutOfOfficeOnly };
}

/// <summary>
/// A found invitation with the decline text it would get (editable) and its own "Decline" button.
/// </summary>
internal sealed partial class CandidateRow(VacationDeclineViewModel page, VacationCandidate candidate, string subject, string detail, string state, string text)
    : ObservableObject
{
    public VacationCandidate Candidate { get; } = candidate;

    public string Subject { get; } = subject;

    public string Detail { get; } = detail;

    [ObservableProperty]
    public partial string State { get; set; } = state;

    /// <summary>The decline text; starts from the template and can be changed before declining.</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = text;

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeclineCommand))]
    public partial bool IsBusy { get; set; }

    [RelayCommand(CanExecute = nameof(CanDecline))]
    private async Task DeclineAsync() => await page.DeclineAsync(this).ConfigureAwait(true);

    private bool CanDecline() => !IsBusy && !page.IsReadOnly;
}

/// <summary>An invitation the owner rejected in the pop-up, with "Offer again" (change reset-rejected-declines).</summary>
internal sealed partial class RejectedRow(VacationDeclineViewModel page, VacationCandidate candidate, string subject, string detail) : ObservableObject
{
    public VacationCandidate Candidate { get; } = candidate;

    public string Subject { get; } = subject;

    public string Detail { get; } = detail;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OfferAgainCommand))]
    public partial bool IsBusy { get; set; }

    [RelayCommand(CanExecute = nameof(CanOfferAgain))]
    private async Task OfferAgainAsync() => await page.OfferAgainAsync(this).ConfigureAwait(true);

    private bool CanOfferAgain() => !IsBusy;
}

/// <summary>
/// Page "Vacation decline" (artboard 11): mode, rules, look-ahead and interval, template with placeholders and
/// preview, found periods and candidates, last declines. Saving writes settings.json; the service then scans.
/// </summary>
internal sealed partial class VacationDeclineViewModel : ObservableObject, IDisposable
{
    private readonly SettingsStore _settings;
    private readonly VacationDeclineService _service;
    private readonly UiDispatcher _ui;
    private readonly ILogger _logger;
    private VacationCandidate? _previewCandidate;

    public VacationDeclineViewModel(SettingsStore settings, VacationDeclineService service, UiDispatcher ui, ILogger logger)
    {
        _settings = settings;
        _service = service;
        _ui = ui;
        _logger = logger;
        Load(settings.Current.VacationDecline);
        _service.Changed += OnServiceChanged;
        RefreshFromService();
    }

    public IReadOnlyList<Choice<VacationMode>> Modes { get; } =
        [.. Enum.GetValues<VacationMode>().Select(m => new Choice<VacationMode>(m, Strings.Mode(m)))];

    public IReadOnlyList<Choice<VacationRuleKind>> RuleKinds { get; } =
        [.. Enum.GetValues<VacationRuleKind>().Select(k => new Choice<VacationRuleKind>(k, Strings.RuleKind(k)))];

    public IReadOnlyList<Choice<int>> LookAheadChoices { get; } = [.. new[] { 30, 90, 180, 366 }.Select(d => new Choice<int>(d, Strings.Days(d)))];

    public IReadOnlyList<Choice<int>> IntervalChoices { get; } = [.. new[] { 5, 15, 60 }.Select(m => new Choice<int>(m, Strings.Minutes(m)))];

    public IReadOnlyList<string> Placeholders { get; } = [.. DeclineTemplate.Placeholders.Select(p => "{" + p + "}")];

    public ObservableCollection<RuleRow> Rules { get; } = [];

    public ObservableCollection<string> Periods { get; } = [];

    public ObservableCollection<CandidateRow> Candidates { get; } = [];

    public ObservableCollection<RejectedRow> Rejected { get; } = [];

    public ObservableCollection<string> Recent { get; } = [];

    [ObservableProperty]
    public partial VacationMode Mode { get; set; }

    [ObservableProperty]
    public partial int LookAheadDays { get; set; }

    [ObservableProperty]
    public partial int IntervalMinutes { get; set; }

    [ObservableProperty]
    public partial string Template { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string UnknownWarning { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Preview { get; private set; } = Strings.VacationPreviewNone;

    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string SaveMessage { get; private set; } = string.Empty;

    /// <summary>A run is in progress: progress bar visible, "Check now" disabled.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CheckButtonText))]
    [NotifyCanExecuteChangedFor(nameof(CheckNowCommand), nameof(DeclineAllCommand))]
    public partial bool IsChecking { get; private set; }

    /// <summary>True while reading the calendar: the total is not known yet.</summary>
    [ObservableProperty]
    public partial bool IsProgressIndeterminate { get; private set; }

    [ObservableProperty]
    public partial double ProgressValue { get; private set; }

    [ObservableProperty]
    public partial double ProgressMaximum { get; private set; } = 1;

    [ObservableProperty]
    public partial string ProgressText { get; private set; } = string.Empty;

    /// <summary>What the last "Check now" found (or why it did not run).</summary>
    [ObservableProperty]
    public partial string ResultText { get; private set; } = string.Empty;

    public string CheckButtonText => IsChecking ? Strings.VacationCheckingButton : Strings.VacationCheckNow;

    private VacationProgress? _lastProgress;

    public bool IsReadOnly => _settings.Current.ReadOnly;

    public bool HasPeriods => Periods.Count > 0;

    public bool HasCandidates => Candidates.Count > 0;

    public bool HasRejected => Rejected.Count > 0;

    public bool HasRecent => Recent.Count > 0;

    public void Dispose() => _service.Changed -= OnServiceChanged;

    partial void OnTemplateChanged(string value)
    {
        var unknown = DeclineTemplate.UnknownPlaceholders(value);
        UnknownWarning = unknown.Count == 0 ? string.Empty : Strings.VacationUnknown(string.Join(", ", unknown.Select(u => "{" + u + "}")));
        UpdatePreview();
    }

    [RelayCommand]
    private void AddRule() => Rules.Add(new RuleRow { Kind = VacationRuleKind.Category });

    [RelayCommand]
    private void RemoveRule(RuleRow? row)
    {
        if (row is not null)
        {
            Rules.Remove(row);
        }
    }

    [RelayCommand]
    private void RestoreDefault() => Template = DeclineTemplate.Default;

    [RelayCommand]
    private void Save()
    {
        var vacation = Build();
        try
        {
            _settings.Update(s =>
            {
                if (vacation.Mode != VacationMode.Off)
                {
                    vacation.LastActiveMode = vacation.Mode;
                }
                else
                {
                    vacation.LastActiveMode = s.VacationDecline.LastActiveMode;
                }

                vacation.Extra = s.VacationDecline.Extra;
                s.VacationDecline = vacation;
            });
            SaveMessage = Strings.VacationSaved;
        }
        catch (IOException ex)
        {
            SaveMessage = ex.Message;
        }
    }

    /// <summary>
    /// Saves the page first, so the check runs with the mode and rules shown here – not with the last saved ones.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanCheckNow))]
    private void CheckNow()
    {
        Save();

        // Immediate feedback; the service confirms within milliseconds.
        IsChecking = true;
        IsProgressIndeterminate = true;
        ProgressText = Strings.VacationStatusRunning;
        ResultText = string.Empty;
        _service.CheckNow();
    }

    private bool CanCheckNow() => !IsChecking;

    /// <summary>"Decline all": every listed invitation with its own (possibly edited) text, one after the other.</summary>
    [RelayCommand(CanExecute = nameof(CanDeclineAll))]
    private async Task DeclineAllAsync()
    {
        foreach (var row in Candidates.ToList())
        {
            if (!await DeclineAsync(row).ConfigureAwait(true))
            {
                break;
            }
        }
    }

    private bool CanDeclineAll() => HasCandidates && !IsReadOnly && !IsChecking;

    /// <summary>Declines one invitation now; true when it worked. The row leaves the list on success.</summary>
    internal async Task<bool> DeclineAsync(CandidateRow row)
    {
        row.IsBusy = true;
        row.State = Strings.Text("CandidateDeclining");
        try
        {
            var result = await _service.DeclineOneAsync(row.Candidate, row.Text, CancellationToken.None).ConfigureAwait(true);
            if (result is { Declined: > 0 })
            {
                Candidates.Remove(row);
                OnPropertyChanged(nameof(HasCandidates));
                DeclineAllCommand.NotifyCanExecuteChanged();
                ResultText = Strings.Text("VacationDeclinedOneFormat", row.Subject);
                _ = LoadRecentAsync();
                return true;
            }

            row.State = Strings.CandidateOpen;
            ResultText = result is null
                ? Strings.VacationStatusSkipped(Strings.Health(AdapterState.Unreachable))
                : Strings.Text("VacationDeclineFailedFormat", row.Subject, result.ErrorCode ?? "–");
            return false;
        }
        catch (Exception ex) when (ex is IOException or SqliteException or OutlookException or InvalidOperationException)
        {
            row.State = Strings.CandidateOpen;
            ResultText = Strings.Text("VacationDeclineFailedFormat", row.Subject, ex.Message);
            return false;
        }
        finally
        {
            row.IsBusy = false;
        }
    }

    /// <summary>"Offer again": forgets the rejection; the service then lists the invitation with the others.</summary>
    internal async Task OfferAgainAsync(RejectedRow row)
    {
        row.IsBusy = true;
        try
        {
            var reset = await _service.OfferAgainAsync(row.Candidate, CancellationToken.None).ConfigureAwait(true);
            ResultText = reset switch
            {
                true => Strings.Text("VacationOfferedAgainFormat", row.Subject),
                null => Strings.VacationStatusSkipped(Strings.Health(AdapterState.Unreachable)),
                false => Strings.Text("VacationOfferAgainFailedFormat", row.Subject, "–"),
            };
        }
        catch (Exception ex) when (ex is IOException or SqliteException or InvalidOperationException)
        {
            ResultText = Strings.Text("VacationOfferAgainFailedFormat", row.Subject, ex.Message);
        }
        finally
        {
            row.IsBusy = false;
        }
    }

    private VacationDeclineSettings Build() => new()
    {
        Mode = Mode,
        Rules = [.. Rules.Select(r => r.ToRule()).Where(r => r.Value.Length > 0)],
        LookAheadDays = LookAheadDays,
        IntervalMinutes = IntervalMinutes,
        Template = DeclineTemplate.IsDefault(Template) ? null : Template,
    };

    private void Load(VacationDeclineSettings vacation)
    {
        Mode = vacation.Mode;
        LookAheadDays = (int)vacation.LookAhead.TotalDays;
        IntervalMinutes = (int)vacation.Interval.TotalMinutes;
        Rules.Clear();
        foreach (var rule in vacation.Rules)
        {
            Rules.Add(RuleRow.From(rule));
        }

        Template = vacation.EffectiveTemplate;
    }

    private void OnServiceChanged(object? sender, EventArgs e) => _ui.Post(RefreshFromService);

    private void RefreshFromService()
    {
        OnPropertyChanged(nameof(IsReadOnly));
        Status = StatusText();
        UpdateProgress();
        var scan = _service.LastResult?.Scan;
        if (scan is not null)
        {
            Periods.Clear();
            foreach (var period in scan.Periods)
            {
                Periods.Add(VacationText.Period(period) + " · " + string.Join(", ", period.Rules));
            }

            Candidates.Clear();
            foreach (var c in scan.Candidates.OrderBy(c => c.Start))
            {
                Candidates.Add(new CandidateRow(
                    this,
                    c,
                    c.Subject ?? "–",
                    Detail(c),
                    c.State?.LastAsked is not null ? Strings.CandidateAsked : c.State?.Reported == true ? Strings.CandidateReported : Strings.CandidateOpen,
                    _service.Preview(Build(), c)?.Text ?? string.Empty));
            }

            Rejected.Clear();
            foreach (var c in scan.Rejected.OrderBy(c => c.Start))
            {
                Rejected.Add(new RejectedRow(this, c, c.Subject ?? "–", Detail(c)));
            }

            _previewCandidate = scan.Candidates.OrderBy(c => c.Start).FirstOrDefault();
            OnPropertyChanged(nameof(HasPeriods));
            OnPropertyChanged(nameof(HasCandidates));
            OnPropertyChanged(nameof(HasRejected));
            DeclineAllCommand.NotifyCanExecuteChanged();
            UpdatePreview();
        }

        _ = LoadRecentAsync();
    }

    private void UpdateProgress()
    {
        if (_service.IsScanning)
        {
            IsChecking = true;
            if (_service.Progress is { } p)
            {
                _lastProgress = p;
                IsProgressIndeterminate = p.Total is null;
                ProgressMaximum = Math.Max(1, p.Total ?? 1);
                ProgressValue = p.Done;
                ProgressText = Strings.VacationProgress(p);
            }

            return;
        }

        if (!IsChecking)
        {
            return;
        }

        // The run started by "Check now" has ended: say what it found.
        IsChecking = false;
        ProgressText = string.Empty;
        ResultText = ResultOf(_service.LastResult);
        _lastProgress = null;
    }

    private string ResultOf(VacationRunResult? result)
    {
        if (result is null)
        {
            return string.Empty;
        }

        if (result.Status is VacationRunStatus.Skipped or VacationRunStatus.Aborted)
        {
            return Strings.VacationStatusSkipped(Strings.Health(result.Health));
        }

        if (result.Scan is not { } scan)
        {
            return Strings.VacationResultOff;
        }

        var read = _lastProgress?.AppointmentsRead ?? 0;
        var entries = _lastProgress?.VacationEntries ?? 0;
        var text = Strings.VacationResult(Time(_service.LastScan), read, entries, scan.Periods.Count, scan.Candidates.Count);
        if (entries == 0)
        {
            text += " " + Strings.VacationResultNoRules;
        }

        return result.Status == VacationRunStatus.Off
            ? text + " " + Strings.VacationResultOff
            : text + " " + Strings.VacationResultActions(result.Declined, result.Reported, result.Rejected, result.Failed);
    }

    private string StatusText()
    {
        if (_service.IsScanning)
        {
            return Strings.VacationStatusRunning;
        }

        if (_service.LastResult is { Status: VacationRunStatus.Skipped or VacationRunStatus.Aborted } skipped)
        {
            return Strings.VacationStatusSkipped(Strings.Health(skipped.Health));
        }

        return Strings.VacationStatus(Time(_service.LastScan), Time(_service.NextScan), _service.DeclinedToday);
    }

    /// <summary>Organizer · start, the second line of an invitation row.</summary>
    private string Detail(VacationCandidate c)
    {
        var start = TimeZoneInfo.ConvertTime(c.Start, _service.Zone);
        return string.Create(CultureInfo.InvariantCulture, $"{c.Organizer} · {start:dd.MM. HH:mm}");
    }

    private string Time(DateTimeOffset? value) =>
        value is { } v ? TimeZoneInfo.ConvertTime(v, _service.Zone).ToString("HH:mm", CultureInfo.InvariantCulture) : "–";

    private void UpdatePreview()
    {
        if (_previewCandidate is null)
        {
            Preview = Strings.VacationPreviewNone;
            return;
        }

        var settings = Build();
        settings.Template = Template;
        Preview = _service.Preview(settings, _previewCandidate)?.Text ?? Strings.VacationPreviewNone;
    }

    private async Task LoadRecentAsync()
    {
        try
        {
            var recent = await _service.RecentDeclinesAsync(10, CancellationToken.None).ConfigureAwait(false);
            _ui.Post(() =>
            {
                Recent.Clear();
                foreach (var r in recent)
                {
                    var time = TimeZoneInfo.ConvertTime(r.Time, _service.Zone);
                    Recent.Add(string.Create(CultureInfo.InvariantCulture, $"{time:dd.MM. HH:mm} · {r.Subject} · {r.Organizer}"));
                }

                OnPropertyChanged(nameof(HasRecent));
            });
        }
        catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException or IOException)
        {
            LogRecentFailed(_logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Recent declines could not be read")]
    private static partial void LogRecentFailed(ILogger logger, Exception exception);
}
