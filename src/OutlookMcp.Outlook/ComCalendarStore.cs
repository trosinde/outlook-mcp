using System.Globalization;
using System.Runtime.InteropServices;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Outlook;

/// <summary>
/// Calendar over COM. Items with IncludeRecurrences + Restrict, because tables do not expand series.
/// Times come from StartUTC/EndUTC.
/// </summary>
internal sealed class ComCalendarStore(OutlookConnection outlook) : ICalendarStore
{
    public Task<Page<CalendarItemSummary>> ListAsync(CalendarQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return outlook.RunAsync(session =>
        {
            using var scope = new ComScope();
            dynamic store = OutlookFolders.Store(session, scope, query.AccountId);
            var storeId = (string)store.StoreID;
            dynamic folder = query.Calendar is null
                ? OutlookFolders.Default(store, scope, OutlookFolders.CalendarFolder, "calendar")
                : OutlookFolders.Folder(store, scope, query.Calendar);

            var items = new List<CalendarItemSummary>();
            var skipped = 0;
            foreach (var item in Expanded(folder, scope, query.Start, query.End))
            {
                if (skipped++ < query.Offset)
                {
                    continue;
                }

                items.Add(Summary(item, storeId));
                if (items.Count > query.Limit)
                {
                    break;
                }
            }

            var more = items.Count > query.Limit;
            return new Page<CalendarItemSummary>(more ? items[..query.Limit] : items, more);
        }, cancellationToken);
    }

    public Task<CalendarItem> GetAsync(string id, CancellationToken cancellationToken) =>
        outlook.RunAsync(session =>
        {
            if (!OutlookIds.TryParseItem(id, out var storeId, out _, out _))
            {
                throw OutlookException.NotFound("Appointment");
            }

            using var scope = new ComScope();
            dynamic item = Open(session, scope, id);

            var attendees = new List<Attendee>();
            dynamic recipients = scope.Track(item.Recipients);
            for (var i = 1; i <= (int)recipients.Count; i++)
            {
                dynamic r = scope.Track(recipients.Item(i));
                attendees.Add(new Attendee(
                    (string)r.Name,
                    ComMailStore.Property(r, "http://schemas.microsoft.com/mapi/proptag/0x39FE001F") as string ?? (string)r.Address,
                    ((int)r.Type) switch { 2 => AttendeeType.Optional, 3 => AttendeeType.Resource, _ => AttendeeType.Required },
                    ((int)r.MeetingResponseStatus) switch
                    {
                        1 => AttendeeResponse.Organizer,
                        2 => AttendeeResponse.Tentative,
                        3 => AttendeeResponse.Accepted,
                        4 => AttendeeResponse.Declined,
                        5 => AttendeeResponse.NotResponded,
                        _ => AttendeeResponse.None,
                    }));
            }

            var organizer = IsOrganizer(item);
            var status = (int)item.MeetingStatus;
            return new CalendarItem(Summary(item, storeId), attendees, (string)item.Body, BodyFormat.Text, organizer,
                organizer ? AttendeeResponse.Organizer : MyResponse((int)item.ResponseStatus),
                organizer ? null : OrganizerName(item, scope),
                status is 5 or 7); // olMeetingCanceled, olMeetingReceivedAndCanceled
        }, cancellationToken);

    /// <summary>Organizer's first and last name from the Exchange address book; null for external organizers.</summary>
    private static PersonName? OrganizerName(dynamic item, ComScope scope)
    {
        try
        {
            dynamic? entry = item.GetOrganizer();
            if ((object?)entry is null)
            {
                return null;
            }

            scope.Track(entry);
            return OutlookFolders.DirectoryName(entry, scope);
        }
        catch (COMException ex) when (!OutlookConnection.IsDisconnected(ex))
        {
            return null;
        }
    }

    public Task<IReadOnlyList<AttendeeAvailability>> GetAvailabilityAsync(AvailabilityQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return outlook.RunAsync<IReadOnlyList<AttendeeAvailability>>(session =>
        {
            using var scope = new ComScope();
            var minutes = Math.Max(1, (int)query.Interval.TotalMinutes);
            var firstDay = TimeZoneInfo.ConvertTime(query.Start, TimeZoneInfo.Local).Date;
            var result = new List<AttendeeAvailability>();
            foreach (var address in query.Attendees)
            {
                dynamic recipient = scope.Track(session.CreateRecipient(address));
                string? freeBusy = null;
                try
                {
                    if ((bool)recipient.Resolve())
                    {
                        // One character per interval from local midnight of the first day: 0 free, 1 tentative, 2 busy, 3 out of office, 4 elsewhere.
                        freeBusy = (string)recipient.FreeBusy(firstDay, minutes, true);
                    }
                }
                catch (COMException ex) when (!OutlookConnection.IsDisconnected(ex))
                {
                    freeBusy = null; // no free/busy published or not an Exchange user
                }

                result.Add(freeBusy is null
                    ? new AttendeeAvailability(address, false, [])
                    : new AttendeeAvailability(address, true, Slots(freeBusy, firstDay, minutes, query.Start, query.End)));
            }

            return result;
        }, cancellationToken);
    }

    /// <summary>Opens an appointment or, for occurrence ids, that occurrence of the series.</summary>
    internal static dynamic Open(dynamic session, ComScope scope, string id)
    {
        if (!OutlookIds.TryParseItem(id, out var storeId, out var entryId, out var occurrence))
        {
            throw OutlookException.NotFound("Appointment");
        }

        dynamic item = ComMailStore.Item(session, scope, entryId, storeId, "Appointment");
        if ((int)item.Class != 26) // olAppointment
        {
            throw OutlookException.NotFound("Appointment");
        }

        return occurrence is { } startUtc
            ? Occurrence(item, scope, entryId, startUtc) ?? throw OutlookException.NotFound("Appointment")
            : item;
    }

    /// <summary>olNonMeeting 0, olMeeting 1, olMeetingCanceled 5 are the user's own; 3 and 7 were received.</summary>
    internal static bool IsOrganizer(dynamic item) => (int)item.MeetingStatus is 0 or 1 or 5;

    /// <summary>OlResponseStatus of the user's own answer.</summary>
    internal static AttendeeResponse MyResponse(int responseStatus) => responseStatus switch
    {
        1 => AttendeeResponse.Organizer,
        2 => AttendeeResponse.Tentative,
        3 => AttendeeResponse.Accepted,
        4 => AttendeeResponse.Declined,
        5 => AttendeeResponse.NotResponded,
        _ => AttendeeResponse.None,
    };

    internal static string StoreOf(string id) =>
        OutlookIds.TryParseItem(id, out var storeId, out _, out _) ? storeId : throw OutlookException.NotFound("Appointment");

    internal static List<BusySlot> Slots(string freeBusy, DateTime firstDayLocal, int minutes, DateTimeOffset from, DateTimeOffset to)
    {
        var slots = new List<BusySlot>();
        for (var i = 0; i < freeBusy.Length; i++)
        {
            var status = freeBusy[i] switch
            {
                '1' => BusyStatus.Tentative,
                '2' => BusyStatus.Busy,
                '3' => BusyStatus.OutOfOffice,
                '4' => BusyStatus.WorkingElsewhere,
                _ => BusyStatus.Free,
            };
            if (status == BusyStatus.Free)
            {
                continue;
            }

            var startLocal = firstDayLocal.AddMinutes((double)i * minutes);
            var start = new DateTimeOffset(startLocal, TimeZoneInfo.Local.GetUtcOffset(startLocal));
            var end = start.AddMinutes(minutes);
            if (end <= from || start >= to)
            {
                continue;
            }

            if (slots.Count > 0 && slots[^1].Status == status && slots[^1].End == start)
            {
                slots[^1] = slots[^1] with { End = end };
            }
            else
            {
                slots.Add(new BusySlot(start, end, status));
            }
        }

        return slots;
    }

    private static IEnumerable<dynamic> Expanded(dynamic folder, ComScope scope, DateTimeOffset from, DateTimeOffset to)
    {
        dynamic items = scope.Track(folder.Items);
        items.Sort("[Start]");
        items.IncludeRecurrences = true;
        // Jet syntax in local time and the user's date format: the form Outlook expects for series expansion.
        var filter = $"[Start] < '{Jet(to)}' AND [End] > '{Jet(from)}'";
        dynamic restricted = scope.Track(items.Restrict(filter));
        for (dynamic? item = restricted.GetFirst(); item is not null; item = restricted.GetNext())
        {
            scope.Track(item);
            if ((int)item.Class != 26)
            {
                continue;
            }

            // Jet works on minutes in local time; check exactly in UTC.
            var start = new DateTimeOffset(DateTime.SpecifyKind((DateTime)item.StartUTC, DateTimeKind.Utc));
            var end = new DateTimeOffset(DateTime.SpecifyKind((DateTime)item.EndUTC, DateTimeKind.Utc));
            if (start < to && end > from)
            {
                yield return item;
            }
        }
    }

    internal static dynamic? Occurrence(dynamic master, ComScope scope, string entryId, DateTime startUtc)
    {
        dynamic folder = scope.Track(master.Parent);
        var start = new DateTimeOffset(startUtc);
        foreach (var item in Expanded(folder, scope, start.AddMinutes(-1), start.AddMinutes(1)))
        {
            if (string.Equals((string)item.EntryID, entryId, StringComparison.OrdinalIgnoreCase)
                && DateTime.SpecifyKind((DateTime)item.StartUTC, DateTimeKind.Utc) == startUtc)
            {
                return item;
            }
        }

        return null;
    }

    private static CalendarItemSummary Summary(dynamic item, string storeId)
    {
        var startUtc = DateTime.SpecifyKind((DateTime)item.StartUTC, DateTimeKind.Utc);
        var recurring = (bool)item.IsRecurring;
        return new CalendarItemSummary(
            OutlookIds.Item(storeId, (string)item.EntryID, recurring ? startUtc : null),
            OutlookIds.Account(storeId),
            (string)item.Subject,
            new DateTimeOffset(startUtc),
            new DateTimeOffset(DateTime.SpecifyKind((DateTime)item.EndUTC, DateTimeKind.Utc)),
            (bool)item.AllDayEvent,
            Empty((string)item.Location),
            Empty((string)item.Organizer),
            (int)item.MeetingStatus != 0, // olNonMeeting
            recurring,
            ((int)item.BusyStatus) switch
            {
                0 => BusyStatus.Free,
                1 => BusyStatus.Tentative,
                3 => BusyStatus.OutOfOffice,
                4 => BusyStatus.WorkingElsewhere,
                _ => BusyStatus.Busy,
            },
            OutlookFolders.SplitCategories((string)item.Categories));
    }

    private static string? Empty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static string Jet(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, TimeZoneInfo.Local).DateTime.ToString("g", CultureInfo.CurrentCulture);
}
