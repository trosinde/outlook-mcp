using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Vacation;

namespace OutlookMcp.Tests;

public sealed class VacationRuleTests
{
    private static readonly DateTimeOffset Day = new(2027, 7, 12, 0, 0, 0, TimeSpan.FromHours(1));

    private static CalendarItemSummary Item(string subject, bool allDay = true, BusyStatus status = BusyStatus.OutOfOffice, params string[] categories) =>
        new("a1", "acc", subject, Day, allDay ? Day.AddDays(12) : Day.AddHours(1), allDay, null, null, false, false, status, categories);

    [Fact]
    public void Default_rule_is_the_category_Ferien()
    {
        var rule = new VacationDeclineSettings().Rules.Single();

        Assert.Equal(VacationRuleKind.Category, rule.Kind);
        Assert.Equal("Ferien", rule.Value);
        Assert.True(VacationRuleMatcher.Matches(rule, Item("Sommer", categories: "Ferien"), body: null));
    }

    [Fact]
    public void Category_is_exact_and_case_insensitive()
    {
        var rule = VacationRule.DefaultRule();

        Assert.True(VacationRuleMatcher.Matches(rule, Item("Sommer", categories: ["Kunde", "FERIEN"]), null));
        Assert.False(VacationRuleMatcher.Matches(rule, Item("Sommer", categories: "Ferienplanung"), null));
        Assert.False(VacationRuleMatcher.Matches(rule, Item("Ferien"), null));
    }

    [Fact]
    public void Tag_matches_subject_or_body()
    {
        var rule = new VacationRule { Kind = VacationRuleKind.Tag, Value = "#ferien" };

        Assert.True(VacationRuleMatcher.Matches(rule, Item("Sommer #Ferien"), null));
        Assert.True(VacationRuleMatcher.Matches(rule, Item("Sommer"), "Bin weg. #FERIEN"));
        Assert.False(VacationRuleMatcher.Matches(rule, Item("Sommer"), "nichts"));
    }

    [Fact]
    public void Tag_with_all_day_only_ignores_a_one_hour_meeting()
    {
        var rule = new VacationRule { Kind = VacationRuleKind.Tag, Value = "#ferien", AllDayOnly = true };

        Assert.False(VacationRuleMatcher.Matches(rule, Item("Planung #ferien", allDay: false), null));
        Assert.True(VacationRuleMatcher.Matches(rule, Item("Planung #ferien", allDay: true), null));
    }

    [Fact]
    public void Out_of_office_only_needs_that_busy_status()
    {
        var rule = new VacationRule { Kind = VacationRuleKind.Category, Value = "Ferien", OutOfOfficeOnly = true };

        Assert.False(VacationRuleMatcher.Matches(rule, Item("Sommer", status: BusyStatus.Busy, categories: "Ferien"), null));
        Assert.True(VacationRuleMatcher.Matches(rule, Item("Sommer", status: BusyStatus.OutOfOffice, categories: "Ferien"), null));
    }

    [Fact]
    public void Empty_rule_value_never_matches()
    {
        var rule = new VacationRule { Kind = VacationRuleKind.Tag, Value = "  " };

        Assert.False(VacationRuleMatcher.Matches(rule, Item("Sommer"), "Text"));
    }

    [Fact]
    public void Any_rule_matches_and_the_first_one_is_named()
    {
        VacationRule[] rules = [new() { Kind = VacationRuleKind.Tag, Value = "[OOO]" }, VacationRule.DefaultRule()];

        Assert.Same(rules[1], VacationRuleMatcher.FirstMatch(rules, Item("Sommer", categories: "Ferien"), null));
        Assert.Null(VacationRuleMatcher.FirstMatch(rules, Item("Sommer"), null));
        Assert.Equal("Category Ferien", VacationRuleMatcher.Describe(rules[1]));
        Assert.Equal("Tag [OOO]", VacationRuleMatcher.Describe(rules[0]));
    }

    [Fact]
    public void Rules_needing_the_body_are_recognised()
    {
        Assert.False(VacationRuleMatcher.NeedsBody([VacationRule.DefaultRule()]));
        Assert.True(VacationRuleMatcher.NeedsBody([new VacationRule { Kind = VacationRuleKind.Tag, Value = "#x" }]));
    }

    [Theory]
    [InlineData(VacationMode.Off, false, VacationMode.Off)]
    [InlineData(VacationMode.Off, true, VacationMode.Off)]
    [InlineData(VacationMode.Automatic, false, VacationMode.Automatic)]
    [InlineData(VacationMode.Automatic, true, VacationMode.ReportOnly)]
    [InlineData(VacationMode.Ask, true, VacationMode.ReportOnly)]
    [InlineData(VacationMode.ReportOnly, false, VacationMode.ReportOnly)]
    public void Read_only_turns_every_mode_but_off_into_report_only(VacationMode mode, bool readOnly, VacationMode expected)
    {
        Assert.Equal(expected, new VacationDeclineSettings { Mode = mode }.EffectiveMode(readOnly));
    }

    [Theory]
    [InlineData(1, 7)]
    [InlineData(90, 90)]
    [InlineData(1000, 366)]
    public void Look_ahead_is_kept_in_range(int days, int expected)
    {
        Assert.Equal(TimeSpan.FromDays(expected), new VacationDeclineSettings { LookAheadDays = days }.LookAhead);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(15, 15)]
    [InlineData(1000, 240)]
    public void Interval_is_kept_in_range(int minutes, int expected)
    {
        Assert.Equal(TimeSpan.FromMinutes(expected), new VacationDeclineSettings { IntervalMinutes = minutes }.Interval);
    }
}
