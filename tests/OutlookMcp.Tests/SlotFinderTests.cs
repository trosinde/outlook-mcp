using OutlookMcp.Core;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Tests;

public class SlotFinderTests
{
    private static readonly TimeZoneInfo Zone = ToolHarness.Zone;
    private static readonly DateTimeOffset Monday = new(2026, 11, 16, 8, 0, 0, TimeSpan.FromHours(1));

    private static IReadOnlyList<(DateTimeOffset Start, DateTimeOffset End)> Find(
        TimeSpan duration, IEnumerable<BusySlot>? busy = null, DateTimeOffset? start = null, DateTimeOffset? end = null, int max = 5) =>
        SlotFinder.Find(start ?? Monday, end ?? Monday.AddDays(5), duration, busy ?? [], WorkingHours.Default, Zone, max);

    [Fact]
    public void First_free_slot_after_a_busy_morning()
    {
        var slots = Find(TimeSpan.FromMinutes(30), [new BusySlot(Monday, Monday.AddHours(3), BusyStatus.Busy)]);

        Assert.Equal(Monday.AddHours(3), slots[0].Start);
    }

    [Fact]
    public void Starts_are_rounded_to_quarter_hours()
    {
        var slots = Find(TimeSpan.FromMinutes(30), start: Monday.AddMinutes(7));

        Assert.Equal(Monday.AddMinutes(15), slots[0].Start);
    }

    [Fact]
    public void Free_and_working_elsewhere_do_not_block_but_tentative_does()
    {
        var busy = new[]
        {
            new BusySlot(Monday, Monday.AddHours(1), BusyStatus.Free),
            new BusySlot(Monday, Monday.AddHours(1), BusyStatus.WorkingElsewhere),
            new BusySlot(Monday.AddHours(1), Monday.AddHours(2), BusyStatus.Tentative),
        };

        var slots = Find(TimeSpan.FromHours(1), busy, max: 2);

        Assert.Equal([Monday, Monday.AddHours(2)], slots.Select(s => s.Start));
    }

    [Fact]
    public void Weekends_and_evenings_are_skipped()
    {
        var friday = Monday.AddDays(4);
        var slots = Find(TimeSpan.FromHours(2), start: friday.AddHours(9), end: friday.AddDays(4));

        Assert.Equal(friday.AddDays(3), slots[0].Start); // next Monday 08:00
    }

    [Fact]
    public void Suggestions_do_not_overlap_and_respect_the_maximum()
    {
        var slots = Find(TimeSpan.FromHours(1), max: 3);

        Assert.Equal([Monday, Monday.AddHours(1), Monday.AddHours(2)], slots.Select(s => s.Start));
    }

    [Fact]
    public void No_slot_when_everything_is_busy()
    {
        Assert.Empty(Find(TimeSpan.FromHours(1), [new BusySlot(Monday.AddDays(-1), Monday.AddDays(6), BusyStatus.OutOfOffice)]));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(30, 40)]
    public void Bad_input_is_invalid_argument(int minutes, int days)
    {
        var error = Assert.Throws<OutlookException>(() => Find(TimeSpan.FromMinutes(minutes), end: Monday.AddDays(days)));

        Assert.Equal(ErrorCodes.InvalidArgument, error.Code);
    }

    [Fact]
    public void Inverted_working_hours_are_rejected()
    {
        var hours = new WorkingHours(new TimeOnly(18, 0), new TimeOnly(8, 0), WorkingHours.Default.Days);

        Assert.Throws<OutlookException>(() => SlotFinder.Find(Monday, Monday.AddDays(1), TimeSpan.FromHours(1), [], hours, Zone, 1));
    }
}
