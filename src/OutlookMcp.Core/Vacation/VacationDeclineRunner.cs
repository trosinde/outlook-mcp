using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Health;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Tools;

namespace OutlookMcp.Core.Vacation;

/// <summary>What the pop-up of mode Ask shows (artboard 12). The text is editable.</summary>
public sealed record VacationPrompt(Guid Id, VacationCandidate Candidate, string Text, DateTimeOffset ExpiresAt);

/// <param name="Text">The text as the user left it; null = unchanged.</param>
public sealed record VacationAnswer(ApprovalAnswer Answer, string? Text = null);

/// <summary>Shows the vacation pop-up and toast; implemented by the manager, faked in tests.</summary>
public interface IVacationApprover
{
    /// <summary>Must return <see cref="ApprovalAnswer.TimedOut"/> once <see cref="VacationPrompt.ExpiresAt"/> has passed.</summary>
    Task<VacationAnswer> AskAsync(VacationPrompt prompt, CancellationToken cancellationToken);
}

public enum VacationRunStatus
{
    /// <summary>Mode Off: nothing scanned.</summary>
    Off,

    /// <summary>Outlook not ready (closed, prompt open …): skipped without error, next interval tries again.</summary>
    Skipped,

    Done,

    /// <summary>Outlook went away during the run; the rest waits for the next scan.</summary>
    Aborted,
}

/// <param name="Scan">What the page lists after the run: open invitations only (declined and failed ones left).</param>
/// <param name="Found">Invitations the scan found before the run acted on them (result line).</param>
public sealed record VacationRunResult(
    VacationRunStatus Status,
    VacationMode Mode,
    VacationScan? Scan,
    AdapterState Health,
    int Declined = 0,
    int Reported = 0,
    int Rejected = 0,
    int Failed = 0,
    string? ErrorCode = null,
    int Found = 0);

/// <summary>
/// One run of the vacation helper (design D4, D6, D9): scan, then per candidate report, ask or decline,
/// remember what was done and write the audit log. The manager only schedules runs.
/// </summary>
public sealed class VacationDeclineRunner(
    IOutlookAdapter adapter,
    VacationScanner scanner,
    IVacationHandledStore handled,
    IAuditLog audit,
    IVacationApprover approver,
    TimeZoneInfo zone,
    TimeProvider time)
{
    public const string AuditClient = "Vacation decline";
    public const string AuditTool = "outlook_calendar_decline";
    public const string ReportedResult = "reported";
    public const string ResetResult = "reset";
    public const int MaxFailures = 3;

    /// <summary>Errors that mean "Outlook is not there right now": stop and retry at the next scan, no failure counted.</summary>
    private static readonly HashSet<string> Transient =
        [ErrorCodes.OutlookNotRunning, ErrorCodes.NewOutlookUnsupported, ErrorCodes.SecurityPrompt, ErrorCodes.OutlookBusy];

    /// <param name="scanWhenOff">"Check now" in mode Off: scan and show periods and candidates, but act on none.</param>
    public async Task<VacationRunResult> RunAsync(
        AppSettings settings, CancellationToken cancellationToken, IProgress<VacationProgress>? progress = null, bool scanWhenOff = false)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var vacation = settings.VacationDecline;
        var mode = vacation.EffectiveMode(settings.ReadOnly);
        if (mode == VacationMode.Off && !scanWhenOff)
        {
            return new VacationRunResult(VacationRunStatus.Off, mode, null, AdapterState.Ready);
        }

        var status = await adapter.GetStatusAsync(cancellationToken).ConfigureAwait(false);
        if (!OutlookHealth.AllowsScan(status.State))
        {
            return new VacationRunResult(VacationRunStatus.Skipped, mode, null, status.State, ErrorCode: status.ErrorCode);
        }

        var entries = 0;
        var read = 0;
        var relay = progress is null ? null : new Relay(p =>
        {
            entries = p.VacationEntries;
            read = p.AppointmentsRead;
            progress.Report(p);
        });
        VacationScan scan;
        try
        {
            scan = await scanner.ScanAsync(vacation, handled, cancellationToken, relay).ConfigureAwait(false);
        }
        catch (OutlookException ex)
        {
            return new VacationRunResult(VacationRunStatus.Aborted, mode, null, AdapterStatus.FromError(ex.Code, ex.Message).State, ErrorCode: ex.Code);
        }

        if (mode == VacationMode.Off)
        {
            return new VacationRunResult(VacationRunStatus.Off, mode, scan, AdapterState.Ready, Found: scan.Candidates.Count);
        }

        var result = new VacationRunResult(VacationRunStatus.Done, mode, scan, AdapterState.Ready, Found: scan.Candidates.Count);
        var done = 0;
        var open = new List<VacationCandidate>();
        var rejected = new List<VacationCandidate>(scan.Rejected);
        progress?.Report(new VacationProgress(VacationScanPhase.Declining, 0, scan.Candidates.Count, entries, read));
        foreach (var candidate in scan.Candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (result.Status == VacationRunStatus.Aborted)
            {
                open.Add(candidate); // not handled in this run
                continue;
            }

            done++;
            progress?.Report(new VacationProgress(VacationScanPhase.Declining, done, scan.Candidates.Count, entries, read));
            result = mode switch
            {
                VacationMode.ReportOnly => await ReportAsync(candidate, result, cancellationToken).ConfigureAwait(false),
                VacationMode.Ask => await AskAsync(candidate, vacation, settings.ApprovalTimeout, result, cancellationToken).ConfigureAwait(false),
                _ => await DeclineAsync(candidate, vacation, Render(vacation, candidate).Text, "automatic", false, ApprovalSource.Policy, result, cancellationToken).ConfigureAwait(false),
            };
            // The page lists what is still open after the run: declined and failed ones leave, rejected ones move.
            var state = await handled.GetAsync(candidate.Id, candidate.Start, cancellationToken).ConfigureAwait(false);
            switch (state?.Outcome)
            {
                case null:
                    open.Add(candidate with { State = state });
                    break;
                case VacationOutcome.Rejected:
                    rejected.Add(candidate with { State = state });
                    break;
            }
        }

        return result with { Scan = scan with { Candidates = open, Rejected = rejected } };
    }

    /// <summary>
    /// "Decline" on the page: declines one listed invitation now, in any mode, with the text the user sees
    /// (null = template). Counts as approved by the user; refused while Read only is on.
    /// </summary>
    public async Task<VacationRunResult> DeclineOneAsync(AppSettings settings, VacationCandidate candidate, string? text, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(candidate);
        var vacation = settings.VacationDecline;
        var result = new VacationRunResult(VacationRunStatus.Done, vacation.Mode, null, AdapterState.Ready);
        if (settings.ReadOnly)
        {
            return result with { ErrorCode = ErrorCodes.DeniedByPolicy };
        }

        // A stale page (the row was declined meanwhile, e.g. by a run): nothing is sent twice; the row leaves the list.
        if ((await handled.GetAsync(candidate.Id, candidate.Start, cancellationToken).ConfigureAwait(false))?.Outcome == VacationOutcome.Declined)
        {
            return result with { Declined = 1 };
        }

        var rendered = Render(vacation, candidate).Text;
        var final = string.IsNullOrWhiteSpace(text) ? rendered : text;
        return await DeclineAsync(candidate, vacation, final, "manual", Edited(rendered, final), ApprovalSource.User, result, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// "Offer again" on the page (design D3): forgets that the owner rejected this occurrence and audits it. Sends
    /// nothing, so it works in every mode and with Read only. False when the occurrence was not rejected.
    /// </summary>
    public async Task<bool> OfferAgainAsync(VacationCandidate candidate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (!await handled.ResetRejectedAsync(candidate.Id, candidate.Start, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await AuditAsync(candidate, "offer_again", false, null, ResetResult, ApprovalSource.User, 0, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The decline text for a candidate, also used for the page preview.</summary>
    public RenderedText Render(VacationDeclineSettings settings, VacationCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(candidate);
        return DeclineTemplate.Render(settings.EffectiveTemplate, new DeclineValues(
            candidate.Organizer,
            candidate.Subject,
            TimeZoneInfo.ConvertTime(candidate.Start, zone),
            candidate.Period.FirstDay,
            candidate.Period.LastDay,
            candidate.Period.ReturnDate,
            candidate.MyName,
            candidate.InvitationText,
            candidate.OrganizerName,
            candidate.Me));
    }

    private async Task<VacationRunResult> ReportAsync(VacationCandidate candidate, VacationRunResult result, CancellationToken cancellationToken)
    {
        if (candidate.State?.Reported == true)
        {
            return result; // reported once, the page still lists it
        }

        await handled.SetReportedAsync(candidate.Id, candidate.Start, time.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        await AuditAsync(candidate, "report_only", false, null, ReportedResult, ApprovalSource.Policy, 0, cancellationToken).ConfigureAwait(false);
        return result with { Reported = result.Reported + 1 };
    }

    private async Task<VacationRunResult> AskAsync(
        VacationCandidate candidate, VacationDeclineSettings settings, TimeSpan timeout, VacationRunResult result, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (candidate.State?.LastAsked is { } asked && Today(asked) == Today(now))
        {
            return result; // at most one pop-up per occurrence and day
        }

        await handled.SetAskedAsync(candidate.Id, candidate.Start, now, cancellationToken).ConfigureAwait(false);
        var rendered = Render(settings, candidate).Text;
        var answer = await approver.AskAsync(new VacationPrompt(Guid.NewGuid(), candidate, rendered, now + timeout), cancellationToken).ConfigureAwait(false);
        switch (answer.Answer)
        {
            case ApprovalAnswer.Approved or ApprovalAnswer.ApprovedForSession:
                var text = answer.Text ?? rendered;
                return await DeclineAsync(candidate, settings, text, "approved", Edited(rendered, text), ApprovalSource.User, result, cancellationToken).ConfigureAwait(false);
            case ApprovalAnswer.Denied:
                await handled.SetOutcomeAsync(candidate.Id, candidate.Start, VacationOutcome.Rejected, time.GetUtcNow(), cancellationToken).ConfigureAwait(false);
                await AuditAsync(candidate, "ask", false, settings, ErrorCodes.DeniedByUser, ApprovalSource.DeniedByUser, 0, cancellationToken).ConfigureAwait(false);
                return result with { Rejected = result.Rejected + 1 };
            default:
                await AuditAsync(candidate, "ask", false, settings, ErrorCodes.DeniedByUser, ApprovalSource.TimedOut, 0, cancellationToken).ConfigureAwait(false);
                return result; // stays open for a later scan
        }
    }

    private async Task<VacationRunResult> DeclineAsync(
        VacationCandidate candidate, VacationDeclineSettings settings, string text, string mode, bool edited, ApprovalSource source,
        VacationRunResult result, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await adapter.CalendarWriter.DeclineAsync(candidate.Id, string.IsNullOrWhiteSpace(text) ? null : text, sendResponse: true, cancellationToken).ConfigureAwait(false);
        }
        catch (OutlookException ex)
        {
            var ms = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            await AuditAsync(candidate, mode, edited, settings, ex.Code, source, ms, cancellationToken).ConfigureAwait(false);
            if (Transient.Contains(ex.Code))
            {
                return result with { Status = VacationRunStatus.Aborted, Health = AdapterStatus.FromError(ex.Code, ex.Message).State, ErrorCode = ex.Code };
            }

            var failures = await handled.AddFailureAsync(candidate.Id, candidate.Start, time.GetUtcNow(), cancellationToken).ConfigureAwait(false);
            if (failures >= MaxFailures)
            {
                await handled.SetOutcomeAsync(candidate.Id, candidate.Start, VacationOutcome.Failed, time.GetUtcNow(), cancellationToken).ConfigureAwait(false);
            }

            return result with { Failed = result.Failed + 1, ErrorCode = ex.Code };
        }

        await handled.SetOutcomeAsync(candidate.Id, candidate.Start, VacationOutcome.Declined, time.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        await AuditAsync(candidate, mode, edited, settings, "ok", source, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds, cancellationToken).ConfigureAwait(false);
        return result with { Declined = result.Declined + 1 };
    }

    /// <summary>Audit entry of the helper (design D9): no decline text, like mail bodies.</summary>
    private Task AuditAsync(
        VacationCandidate candidate, string mode, bool edited, VacationDeclineSettings? settings, string resultCode, ApprovalSource source, long ms,
        CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("subject", candidate.Subject);
            writer.WriteString("organizer", candidate.Organizer);
            writer.WriteString("start", TimeZoneInfo.ConvertTime(candidate.Start, zone).ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture));
            writer.WriteString("mode", mode);
            if (settings is not null)
            {
                writer.WriteBoolean("text_edited", edited);
                writer.WriteString("template", settings.UsesDefaultTemplate ? "default" : "custom");
            }

            writer.WriteEndObject();
        }

        var parameters = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        return audit.WriteAsync(new AuditEntry(time.GetUtcNow(), AuditClient, AuditTool, parameters, resultCode, source, ms), cancellationToken);
    }

    private DateOnly Today(DateTimeOffset value) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(value, zone).DateTime);

    private static bool Edited(string rendered, string text) =>
        !string.Equals(rendered.ReplaceLineEndings("\n").Trim(), text.ReplaceLineEndings("\n").Trim(), StringComparison.Ordinal);

    /// <summary>Passes progress on synchronously; the run keeps the counts of the scan for its own steps.</summary>
    private sealed class Relay(Action<VacationProgress> report) : IProgress<VacationProgress>
    {
        public void Report(VacationProgress value) => report(value);
    }
}
