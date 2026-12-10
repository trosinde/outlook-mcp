using System.Globalization;
using System.Resources;
using System.Text;

namespace OutlookMcp.Manager.Resources;

/// <summary>All user-visible texts, from resources. English only (decision 0018).</summary>
internal static class Strings
{
    private static readonly ResourceManager Manager = new("OutlookMcp.Manager.Resources.Strings", typeof(Strings).Assembly);

    public static string AppTitle => Get(nameof(AppTitle));

    public static string TrayStatusReady => Get(nameof(TrayStatusReady));

    public static string TrayOneClient => Get(nameof(TrayOneClient));

    public static string TrayAutostart => Get(nameof(TrayAutostart));

    public static string TrayExit => Get(nameof(TrayExit));

    public static string TrayReadOnly => Get(nameof(TrayReadOnly));

    public static string TraySettingsBroken => Get(nameof(TraySettingsBroken));

    public static string ApprovalTitle => Get(nameof(ApprovalTitle));

    public static string ApprovalTool => Get(nameof(ApprovalTool));

    public static string ApprovalFrom => Get(nameof(ApprovalFrom));

    public static string ApprovalTo => Get(nameof(ApprovalTo));

    public static string ApprovalCc => Get(nameof(ApprovalCc));

    public static string ApprovalSubject => Get(nameof(ApprovalSubject));

    public static string ApprovalSession => Get(nameof(ApprovalSession));

    public static string ApprovalApprove => Get(nameof(ApprovalApprove));

    public static string ApprovalDeny => Get(nameof(ApprovalDeny));

    public static string TrayVacationOn => Get(nameof(TrayVacationOn));

    public static string TrayVacationOpen => Get(nameof(TrayVacationOpen));

    public static string TrayVacationRecent => Get(nameof(TrayVacationRecent));

    public static string TrayVacationNever => Get(nameof(TrayVacationNever));

    public static string VacationTitle => Get(nameof(VacationTitle));

    public static string VacationIntro => Get(nameof(VacationIntro));

    public static string VacationCheckNow => Get(nameof(VacationCheckNow));

    public static string VacationSave => Get(nameof(VacationSave));

    public static string VacationSaved => Get(nameof(VacationSaved));

    public static string VacationMode => Get(nameof(VacationMode));

    public static string VacationStatusRunning => Get(nameof(VacationStatusRunning));

    public static string VacationResultOff => Get(nameof(VacationResultOff));

    public static string VacationResultNoRules => Get(nameof(VacationResultNoRules));

    public static string VacationCheckingButton => Get(nameof(VacationCheckingButton));

    public static string VacationProgress(OutlookMcp.Core.Vacation.VacationProgress p) => p.Phase switch
    {
        OutlookMcp.Core.Vacation.VacationScanPhase.Reading => Format("VacationProgressReadingFormat", p.AppointmentsRead, p.VacationEntries),
        OutlookMcp.Core.Vacation.VacationScanPhase.Checking => Format("VacationProgressCheckingFormat", p.Done, p.Total ?? 0),
        _ => Format("VacationProgressDecliningFormat", p.Done, p.Total ?? 0),
    };

    public static string VacationResult(string time, int read, int entries, int periods, int invitations) =>
        Format("VacationResultFormat", time, read, entries, periods, invitations);

    public static string VacationResultActions(int declined, int reported, int rejected, int failed) =>
        Format("VacationResultActionsFormat", declined, reported, rejected, failed);

    public static string VacationReadOnlyHint => Get(nameof(VacationReadOnlyHint));

    public static string VacationRules => Get(nameof(VacationRules));

    public static string VacationAddRule => Get(nameof(VacationAddRule));

    public static string VacationRulesHint => Get(nameof(VacationRulesHint));

    public static string VacationRuleKind => Get(nameof(VacationRuleKind));

    public static string VacationRuleValue => Get(nameof(VacationRuleValue));

    public static string VacationAllDayOnly => Get(nameof(VacationAllDayOnly));

    public static string VacationOutOfOfficeOnly => Get(nameof(VacationOutOfOfficeOnly));

    public static string VacationRemove => Get(nameof(VacationRemove));

    public static string VacationLookAhead => Get(nameof(VacationLookAhead));

    public static string VacationInterval => Get(nameof(VacationInterval));

    public static string VacationTemplate => Get(nameof(VacationTemplate));

    public static string VacationRestoreDefault => Get(nameof(VacationRestoreDefault));

    public static string VacationInsertPlaceholder => Get(nameof(VacationInsertPlaceholder));

    public static string VacationPeriods => Get(nameof(VacationPeriods));

    public static string VacationNoPeriods => Get(nameof(VacationNoPeriods));

    public static string VacationCandidates => Get(nameof(VacationCandidates));

    public static string VacationNoCandidates => Get(nameof(VacationNoCandidates));

    public static string VacationPreview => Get(nameof(VacationPreview));

    public static string VacationPreviewNone => Get(nameof(VacationPreviewNone));

    public static string VacationRecent => Get(nameof(VacationRecent));

    public static string VacationNoRecent => Get(nameof(VacationNoRecent));

    public static string CandidateOpen => Get(nameof(CandidateOpen));

    public static string CandidateReported => Get(nameof(CandidateReported));

    public static string CandidateAsked => Get(nameof(CandidateAsked));

    public static string VacationApprovalTitle => Get(nameof(VacationApprovalTitle));

    public static string VacationApprovalHeadline => Get(nameof(VacationApprovalHeadline));

    public static string VacationApprovalInvitation => Get(nameof(VacationApprovalInvitation));

    public static string VacationApprovalFrom => Get(nameof(VacationApprovalFrom));

    public static string VacationApprovalWhen => Get(nameof(VacationApprovalWhen));

    public static string VacationApprovalVacation => Get(nameof(VacationApprovalVacation));

    public static string VacationApprovalText => Get(nameof(VacationApprovalText));

    public static string VacationApprovalSend => Get(nameof(VacationApprovalSend));

    public static string VacationToastDecline => Get(nameof(VacationToastDecline));

    public static string VacationToastEdit => Get(nameof(VacationToastEdit));

    public static string Health(OutlookMcp.Core.Stores.AdapterState? state) => Get("Health_" + (state?.ToString() ?? "Checking"));

    public static string Mode(OutlookMcp.Core.Configuration.VacationMode mode) => Get("Mode_" + mode);

    /// <summary>Short Outlook state for the pill in the tray menu ("OK", "Not running" …).</summary>
    public static string HealthShort(OutlookMcp.Core.Stores.AdapterState? state) => Get("HealthShort_" + (state?.ToString() ?? "Checking"));

    public static string TrayOutlookRow => Get(nameof(TrayOutlookRow));

    public static string TrayVacationRow => Get(nameof(TrayVacationRow));

    public static string RuleKind(OutlookMcp.Core.Configuration.VacationRuleKind kind) => Get("RuleKind_" + kind);

    public static string TrayVacation(OutlookMcp.Core.Configuration.VacationMode mode) => Format("TrayVacationFormat", Mode(mode));

    public static string TrayVacationDetail(string lastCheck, int declinedToday) => Format("TrayVacationDetailFormat", lastCheck, declinedToday);

    public static string VacationStatus(string lastCheck, string nextCheck, int declinedToday) => Format("VacationStatusFormat", lastCheck, nextCheck, declinedToday);

    public static string VacationStatusSkipped(string reason) => Format("VacationStatusSkippedFormat", reason);

    public static string Days(int days) => Format("DaysFormat", days);

    public static string Minutes(int minutes) => Format("MinutesFormat", minutes);

    public static string VacationUnknown(string names) => Format("VacationUnknownFormat", names);

    public static string VacationToast(string? subject) => Format("VacationToastFormat", subject ?? "–");

    public static string Clients(int count) => count == 1 ? TrayOneClient : Format("TrayClientsFormat", count);

    public static string Pending(int count) => Format("TrayPendingFormat", count);

    public static string StatusPending(int count) => Format("TrayStatusPendingFormat", count);

    public static string ExpiresIn(TimeSpan left) => Format("ApprovalExpiresFormat", left.ToString(@"mm\:ss", CultureInfo.InvariantCulture));

    /// <summary>"Claude Code wants to send a mail".</summary>
    public static string Headline(string? client, string tool) =>
        Format("ApprovalHeadlineFormat", string.IsNullOrWhiteSpace(client) || client == "unknown" ? Get("ApprovalUnknownClient") : client,
            Manager.GetString("Action_" + tool, CultureInfo.CurrentUICulture) ?? tool);

    private static string Format(string name, params object[] values) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Get(name)), values);

    /// <summary>Text by key, for the pages of the main window (markup: <c>{res:Text Key}</c>).</summary>
    public static string Text(string key) => Get(key);

    public static string Text(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Get(key)), args);

    private static string Get(string name) => Manager.GetString(name, CultureInfo.CurrentUICulture) ?? name;
}
