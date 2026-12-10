using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Vacation;

/// <summary>An invitation of someone else that starts in a vacation period (design D3). One per occurrence.</summary>
/// <param name="MyName">Display name of the account the invitation is in ({my_name}).</param>
/// <param name="State">What the helper did with it before, if anything (never handled: Outcome is null).</param>
public sealed record VacationCandidate(
    string Id,
    string AccountId,
    string? Subject,
    string? Organizer,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool IsRecurring,
    VacationPeriod Period,
    string? InvitationText,
    string? MyName,
    HandledState? State);

public sealed record VacationScan(IReadOnlyList<VacationPeriod> Periods, IReadOnlyList<VacationCandidate> Candidates);

/// <summary>Finds vacation periods and candidates in the default calendar of every visible account (design D2, D3).</summary>
public sealed class VacationScanner(IOutlookAdapter adapter, AccountVisibility visibility, TimeZoneInfo zone, TimeProvider time)
{
    /// <summary>Own entries that ended this long ago still count, so a running vacation keeps its first day.</summary>
    private static readonly TimeSpan LookBack = TimeSpan.FromDays(14);

    public async Task<VacationScan> ScanAsync(VacationDeclineSettings settings, IVacationHandledStore handled, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(handled);
        var now = time.GetUtcNow();
        var until = now + settings.LookAhead;
        var accounts = (await adapter.Mail.ListAccountsAsync(cancellationToken).ConfigureAwait(false))
            .Where(a => a.Kind != AccountKind.DataFile && visibility.IsCalendarVisible(a))
            .ToList();

        var entries = new List<VacationEntry>();
        var meetings = new List<(MailAccount Account, CalendarItemSummary Item)>();
        foreach (var account in accounts)
        {
            await foreach (var item in ListAsync(account.Id, now - LookBack, until, cancellationToken).ConfigureAwait(false))
            {
                if (await VacationRuleOfAsync(item, settings.Rules, cancellationToken).ConfigureAwait(false) is { } rule)
                {
                    entries.Add(new VacationEntry(item.Start, item.End, item.AllDay, VacationRuleMatcher.Describe(rule)));
                }
                else if (item.IsMeeting && item.Start >= now && item.Start < until)
                {
                    meetings.Add((account, item));
                }
            }
        }

        var periods = VacationPeriods.Build(entries, zone);
        var candidates = new List<VacationCandidate>();
        foreach (var (account, summary) in meetings)
        {
            if (periods.FirstOrDefault(p => p.Contains(summary.Start)) is not { } period)
            {
                continue;
            }

            var item = await adapter.Calendar.GetAsync(summary.Id, cancellationToken).ConfigureAwait(false);
            if (item.UserIsOrganizer || item.MyResponse == AttendeeResponse.Declined)
            {
                continue; // own meetings are never touched; declined ones are done
            }

            var state = await handled.GetAsync(summary.Id, summary.Start, cancellationToken).ConfigureAwait(false);
            if (state?.Outcome is not null)
            {
                continue;
            }

            candidates.Add(new VacationCandidate(
                summary.Id, account.Id, summary.Subject, summary.Organizer, summary.Start, summary.End, summary.IsRecurring,
                period, item.Body, account.DisplayName, state));
        }

        return new VacationScan([.. periods.Where(p => p.End > now)], candidates);
    }

    /// <summary>Own appointment without other attendees whose rule matches, or null.</summary>
    private async Task<VacationRule?> VacationRuleOfAsync(CalendarItemSummary item, IReadOnlyList<VacationRule> rules, CancellationToken cancellationToken)
    {
        var bySummary = VacationRuleMatcher.FirstMatch(rules, item, body: null);
        if (bySummary is null && !VacationRuleMatcher.NeedsBody(rules))
        {
            return null;
        }

        if (bySummary is not null && !item.IsMeeting)
        {
            return bySummary; // a plain appointment is always the user's own and has no attendees
        }

        var full = await adapter.Calendar.GetAsync(item.Id, cancellationToken).ConfigureAwait(false);
        var own = full.UserIsOrganizer && full.Attendees.All(a => a.Response == AttendeeResponse.Organizer);
        return own ? bySummary ?? VacationRuleMatcher.FirstMatch(rules, item, full.Body) : null;
    }

    private async IAsyncEnumerable<CalendarItemSummary> ListAsync(
        string accountId, DateTimeOffset from, DateTimeOffset until, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var offset = 0;
        while (true)
        {
            var page = await adapter.Calendar.ListAsync(
                new CalendarQuery { AccountId = accountId, Start = from, End = until, Limit = Limits.Maximum, Offset = offset },
                cancellationToken).ConfigureAwait(false);
            foreach (var item in page.Items)
            {
                yield return item;
            }

            if (!page.HasMore || page.Items.Count == 0)
            {
                yield break;
            }

            offset += page.Items.Count;
        }
    }
}
