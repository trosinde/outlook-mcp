using OutlookMcp.Core.Vacation;

namespace OutlookMcp.Tests;

public sealed class VacationPeriodTests
{
    private static readonly TimeZoneInfo Zone = ToolHarness.Zone;

    private static DateTimeOffset Local(int month, int day, int hour = 0) => new(2027, month, day, hour, 0, 0, TimeSpan.FromHours(1));

    private static VacationEntry AllDay(int month, int firstDay, int lastDay, string rule = "Category Ferien") =>
        new(Local(month, firstDay), Local(month, lastDay).AddDays(1), true, rule);

    [Fact]
    public void Single_all_day_entry_gives_its_dates_and_the_next_weekday_as_return()
    {
        var period = Assert.Single(VacationPeriods.Build([AllDay(7, 12, 23)], Zone));

        Assert.Equal(new DateOnly(2027, 7, 12), period.FirstDay);
        Assert.Equal(new DateOnly(2027, 7, 23), period.LastDay);
        Assert.Equal(new DateOnly(2027, 7, 26), period.ReturnDate); // Friday → Monday
        Assert.Equal(["Category Ferien"], period.Rules);
    }

    [Fact]
    public void Two_weeks_across_a_weekend_are_one_period()
    {
        var periods = VacationPeriods.Build([AllDay(7, 19, 23), AllDay(7, 12, 16)], Zone);

        var period = Assert.Single(periods);
        Assert.Equal(new DateOnly(2027, 7, 12), period.FirstDay);
        Assert.Equal(new DateOnly(2027, 7, 23), period.LastDay);
        Assert.Equal(new DateOnly(2027, 7, 26), period.ReturnDate);
        Assert.True(period.Contains(Local(7, 17, 10))); // the Saturday in between
    }

    [Fact]
    public void Overlapping_and_touching_entries_are_merged_with_all_rules()
    {
        var periods = VacationPeriods.Build([AllDay(7, 12, 14), AllDay(7, 14, 15, "Tag #ferien"), AllDay(7, 16, 16)], Zone);

        var period = Assert.Single(periods);
        Assert.Equal(new DateOnly(2027, 7, 16), period.LastDay);
        Assert.Equal(["Category Ferien", "Tag #ferien"], period.Rules);
    }

    [Fact]
    public void A_working_day_in_between_keeps_two_periods()
    {
        var periods = VacationPeriods.Build([AllDay(7, 12, 14), AllDay(7, 16, 16)], Zone);

        Assert.Equal(2, periods.Count);
        Assert.Equal(new DateOnly(2027, 7, 15), periods[0].ReturnDate);
    }

    [Fact]
    public void Timed_entry_covers_its_day_and_starts_at_its_time()
    {
        var period = Assert.Single(VacationPeriods.Build([new VacationEntry(Local(7, 12, 8), Local(7, 12, 12), false, "Tag x")], Zone));

        Assert.Equal(new DateOnly(2027, 7, 12), period.FirstDay);
        Assert.Equal(new DateOnly(2027, 7, 12), period.LastDay);
        Assert.Equal(new DateOnly(2027, 7, 13), period.ReturnDate);
        Assert.False(period.Contains(Local(7, 12, 7)));
        Assert.True(period.Contains(Local(7, 12, 8)));
        Assert.False(period.Contains(Local(7, 12, 12)));
    }

    [Fact]
    public void Only_starts_inside_count()
    {
        var period = Assert.Single(VacationPeriods.Build([AllDay(7, 12, 23)], Zone));

        Assert.False(period.Contains(Local(7, 11, 23))); // starts the evening before, ends inside
        Assert.True(period.Contains(Local(7, 12, 0)));
        Assert.True(period.Contains(Local(7, 23, 23)));
        Assert.False(period.Contains(Local(7, 24, 0)));
    }

    [Fact]
    public void Daylight_saving_change_does_not_shift_the_days()
    {
        var zone = Zurich();
        var start = new DateTimeOffset(2027, 3, 22, 0, 0, 0, TimeSpan.FromHours(1));
        var end = new DateTimeOffset(2027, 4, 3, 0, 0, 0, TimeSpan.FromHours(2)); // all-day until Friday 2 April, summer time

        var period = Assert.Single(VacationPeriods.Build([new VacationEntry(start, end, true, "Category Ferien")], zone));

        Assert.Equal(new DateOnly(2027, 3, 22), period.FirstDay);
        Assert.Equal(new DateOnly(2027, 4, 2), period.LastDay);
        Assert.Equal(new DateOnly(2027, 4, 5), period.ReturnDate);
    }

    [Fact]
    public void No_entries_no_periods()
    {
        Assert.Empty(VacationPeriods.Build([], Zone));
    }

    private static TimeZoneInfo Zurich() =>
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Zurich", out var zone) ? zone : TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
}
