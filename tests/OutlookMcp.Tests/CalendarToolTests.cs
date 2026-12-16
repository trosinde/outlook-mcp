using OutlookMcp.Core;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Tools;

namespace OutlookMcp.Tests;

public sealed class CalendarToolTests : IAsyncDisposable
{
    private readonly ToolHarness _h = new();

    [Fact]
    public async Task List_defaults_to_the_next_seven_days()
    {
        var json = await _h.OkAsync("outlook_calendar_list");

        var items = json.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["Teamrunde", "Fokuszeit"], items.Take(2).Select(i => i.GetProperty("subject").GetString()));
        Assert.Equal("2026-11-13T10:00:00+01:00", items[0].GetProperty("start").GetString());
        Assert.True(items[0].GetProperty("is_recurring").GetBoolean());
        var windowEnd = DateTimeOffset.Parse("2026-11-19T09:00:00+01:00", System.Globalization.CultureInfo.InvariantCulture);
        Assert.All(items, i => Assert.True(DateTimeOffset.Parse(i.GetProperty("start").GetString()!, System.Globalization.CultureInfo.InvariantCulture) < windowEnd));
    }

    [Fact]
    public async Task Each_occurrence_of_a_series_has_its_own_id()
    {
        var json = await _h.OkAsync("outlook_calendar_list", new() { ["start"] = "2026-11-12", ["end"] = "2026-11-26" });

        var series = json.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("subject").GetString() == "Teamrunde").ToList();
        Assert.Equal(2, series.Count);
        Assert.NotEqual(series[0].GetProperty("id").GetString(), series[1].GetProperty("id").GetString());
        Assert.Equal("2026-11-20T10:00:00+01:00", series[1].GetProperty("start").GetString());
    }

    [Fact]
    public async Task Get_returns_an_occurrence_with_attendees()
    {
        var id = (await _h.OkAsync("outlook_calendar_list")).GetProperty("items")[0].GetProperty("id").GetString();

        var json = await _h.OkAsync("outlook_calendar_get", new() { ["id"] = id });

        Assert.Equal("Teamrunde", json.GetProperty("appointment").GetProperty("subject").GetString());
        var attendee = json.GetProperty("attendees")[0];
        Assert.Equal("kollege@example.com", attendee.GetProperty("address").GetString());
        Assert.Equal("accepted", attendee.GetProperty("response").GetString());
    }

    [Theory]
    [InlineData("2026-11-12", "2026-11-11")]
    [InlineData("2026-01-01", "2027-06-01")]
    public async Task List_rejects_bad_ranges(string start, string end)
    {
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_calendar_list", new() { ["start"] = start, ["end"] = end }));
    }

    [Fact]
    public async Task Unknown_appointment_is_not_found()
    {
        Assert.Equal(ErrorCodes.NotFound, await _h.ErrorCodeAsync("outlook_calendar_get", new() { ["id"] = "nope" }));
    }

    [Fact]
    public async Task Availability_shows_busy_slots_and_unknown_people()
    {
        var json = await _h.OkAsync("outlook_calendar_check_availability", new()
        {
            ["attendees"] = new[] { "kollege@example.com", "unbekannt@example.com" },
            ["start"] = "2026-11-13T08:00",
            ["end"] = "2026-11-13T18:00",
        });

        var people = json.GetProperty("attendees");
        Assert.True(people[0].GetProperty("resolved").GetBoolean());
        Assert.False(people[0].GetProperty("free_in_window").GetBoolean());
        Assert.Equal("2026-11-13T11:00:00+01:00", people[0].GetProperty("busy")[0].GetProperty("start").GetString());
        Assert.False(people[1].GetProperty("resolved").GetBoolean());
    }

    [Fact]
    public async Task Availability_needs_attendees()
    {
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_calendar_check_availability", new()
        {
            ["attendees"] = Array.Empty<string>(),
            ["start"] = "2026-11-13T08:00",
            ["end"] = "2026-11-13T18:00",
        }));
    }

    [Fact]
    public async Task Suggestions_avoid_own_and_attendee_busy_times()
    {
        // Own: Teamrunde 10:00-11:00 local; colleague busy 11:00-13:00 local on 13 Nov.
        var json = await _h.OkAsync("outlook_calendar_suggest_alternative", new()
        {
            ["duration_minutes"] = 60,
            ["start"] = "2026-11-13T09:30",
            ["end"] = "2026-11-13T18:00",
            ["attendees"] = new[] { "kollege@example.com" },
            ["max_suggestions"] = 2,
        });

        var first = json.GetProperty("suggestions")[0];
        Assert.Equal("2026-11-13T13:00:00+01:00", first.GetProperty("start").GetString());
        Assert.Equal("2026-11-13T14:00:00+01:00", first.GetProperty("end").GetString());
        Assert.Equal(2, json.GetProperty("suggestions").GetArrayLength());
    }

    [Fact]
    public async Task Suggestions_with_unknown_attendee_fail()
    {
        Assert.Equal(ErrorCodes.NotFound, await _h.ErrorCodeAsync("outlook_calendar_suggest_alternative", new()
        {
            ["duration_minutes"] = 30,
            ["attendees"] = new[] { "unbekannt@example.com" },
        }));
    }

    [Theory]
    [InlineData("duration_minutes", 0)]
    [InlineData("max_suggestions", 50)]
    [InlineData("workday_start", "8 Uhr")]
    public async Task Suggestions_reject_bad_parameters(string name, object value)
    {
        var args = new Dictionary<string, object?> { ["duration_minutes"] = 30, [name] = value };

        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_calendar_suggest_alternative", args));
    }

    [Fact]
    public async Task Tools_follow_adapter_capabilities()
    {
        await using var limited = new ToolHarness(capabilities: AdapterCapabilities.ReadMail);
        var client = await limited.ConnectAsync();

        var tools = (await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken)).Select(t => t.Name).ToList();

        Assert.Contains("outlook_mail_list", tools);
        Assert.DoesNotContain("outlook_calendar_list", tools);
        Assert.DoesNotContain("outlook_mail_list_categories", tools);
        Assert.Contains("outlook_mail_save_attachments", tools);
        Assert.Equal(4, tools.Count);
    }

    [Fact]
    public void Catalog_lists_exactly_the_spec_names()
    {
        Assert.Equal(9, ToolCatalog.ReadToolNames.Count);
        Assert.All(ToolCatalog.ReadToolNames, n => Assert.Matches("^outlook_(mail|calendar)_[a-z_]+$", n));
    }

    public ValueTask DisposeAsync() => _h.DisposeAsync();
}
