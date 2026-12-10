using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Vacation;
using OutlookMcp.Manager.Resources;
using OutlookMcp.Manager.Tray;

namespace OutlookMcp.Manager.Pages;

/// <summary>One audit entry as a row (artboard 5).</summary>
internal sealed record LogRow(AuditEntry Entry, string Time, TrayPill Result)
{
    public string Client => Entry.Client;

    public string Tool => Entry.Tool;

    public string Approval => Strings.Text("Approval_" + Entry.Approval);

    public string Duration => Entry.DurationMs.ToString(CultureInfo.CurrentCulture) + " ms";
}

internal sealed record Choice<T>(T Value, string Label);

/// <summary>Page Log (artboard 5): filterable list of all calls, detail view and CSV export (design D4).</summary>
internal sealed partial class LogViewModel(SqliteAuditLog audit, TimeProvider time) : ObservableObject, IPage
{
    public const int MaxRows = 2000;

    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    private IReadOnlyList<AuditEntry> _all = [];
    private string _vacationFilter = string.Empty;

    public static string AllLabel => Strings.Text("LogAll");

    public ObservableCollection<LogRow> Rows { get; } = [];

    public ObservableCollection<string> Tools { get; } = [];

    public ObservableCollection<string> Clients { get; } = [];

    public IReadOnlyList<Choice<AuditOutcome>> Outcomes { get; } =
    [
        new(AuditOutcome.All, Strings.Text("LogOutcomeAll")),
        new(AuditOutcome.Ok, Strings.Text("LogOutcomeOk")),
        new(AuditOutcome.Errors, Strings.Text("LogOutcomeErrors")),
        new(AuditOutcome.Denied, Strings.Text("LogOutcomeDenied")),
    ];

    public IReadOnlyList<Choice<int>> Periods { get; } =
    [
        new(1, Strings.Text("LogPeriodDay")),
        new(7, Strings.Text("LogPeriodWeek")),
        new(30, Strings.Text("LogPeriodMonth")),
        new(3650, Strings.Text("LogPeriodAll")),
    ];

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Tool { get; set; } = AllLabel;

    [ObservableProperty]
    public partial string Client { get; set; } = AllLabel;

    [ObservableProperty]
    public partial Choice<AuditOutcome>? Outcome { get; set; }

    [ObservableProperty]
    public partial Choice<int>? Period { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Details))]
    public partial LogRow? Selected { get; set; }

    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    /// <summary>Parameters as indented JSON; the audit log never holds mail text (spec section 5).</summary>
    public string Details
    {
        get
        {
            if (Selected is not { } row)
            {
                return string.Empty;
            }

            try
            {
                using var doc = JsonDocument.Parse(row.Entry.Parameters);
                return JsonSerializer.Serialize(doc.RootElement, Pretty);
            }
            catch (JsonException)
            {
                return row.Entry.Parameters;
            }
        }
    }

    public void OnShown() => _ = ReloadAsync();

    /// <summary>"Recent declines": only the vacation helper, last 30 days.</summary>
    public void FilterVacation()
    {
        _vacationFilter = VacationDeclineRunner.AuditClient;
        Text = string.Empty;
        Outcome = Outcomes[0];
        Period = Periods[2];
        Tool = AllLabel;
    }

    [RelayCommand]
    private async Task ReloadAsync()
    {
        Outcome ??= Outcomes[0];
        Period ??= Periods[0];
        try
        {
            _all = await audit.ReadAsync(time.GetUtcNow().AddDays(-3650), MaxRows, CancellationToken.None).ConfigureAwait(true);
        }
        catch (SqliteException ex)
        {
            _all = [];
            Summary = ex.Message;
            return;
        }

        Fill(Tools, _all.Select(e => e.Tool));
        Fill(Clients, _all.Select(e => e.Client));
        if (_vacationFilter.Length > 0)
        {
            if (!Clients.Contains(_vacationFilter))
            {
                Clients.Add(_vacationFilter);
            }

            Client = _vacationFilter;
            _vacationFilter = string.Empty;
        }

        Apply();
    }

    partial void OnTextChanged(string value) => Apply();

    partial void OnToolChanged(string value) => Apply();

    partial void OnClientChanged(string value) => Apply();

    partial void OnOutcomeChanged(Choice<AuditOutcome>? value) => Apply();

    partial void OnPeriodChanged(Choice<int>? value) => Apply();

    private AuditFilter Filter() => new(
        Text,
        Tool == AllLabel ? null : Tool,
        Client == AllLabel ? null : Client,
        Outcome?.Value ?? AuditOutcome.All,
        time.GetUtcNow().AddDays(-(Period?.Value ?? 1)));

    private void Apply()
    {
        Rows.Clear();
        foreach (var e in AuditQuery.Apply(_all, Filter()))
        {
            Rows.Add(new LogRow(
                e,
                TimeZoneInfo.ConvertTime(e.Time, TimeZoneInfo.Local).ToString("g", CultureInfo.CurrentCulture),
                AuditQuery.IsDenied(e) ? new TrayPill(e.Result, TrayTone.Attention)
                : AuditQuery.IsError(e) ? new TrayPill(e.Result, TrayTone.Error)
                : new TrayPill(e.Result, TrayTone.Ok)));
        }

        Summary = Strings.Text("LogSummaryFormat", Rows.Count, _all.Count);
    }

    [RelayCommand]
    private void ResetFilter()
    {
        Text = string.Empty;
        Tool = AllLabel;
        Client = AllLabel;
        Outcome = Outcomes[0];
        Period = Periods[0];
    }

    [RelayCommand]
    private void ExportCsv()
    {
        var dialog = new SaveFileDialog
        {
            FileName = "outlook-mcp-log.csv",
            Filter = "CSV (*.csv)|*.csv",
            DefaultExt = ".csv",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(dialog.FileName, AuditQuery.ToCsv(Rows.Select(r => r.Entry), TimeZoneInfo.Local), new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            Summary = Strings.Text("LogExportedFormat", Rows.Count, dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Summary = ex.Message;
        }
    }

    private static void Fill(ObservableCollection<string> target, IEnumerable<string> values)
    {
        target.Clear();
        target.Add(AllLabel);
        foreach (var v in values.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase))
        {
            target.Add(v);
        }
    }
}
