using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Vacation;

namespace OutlookMcp.Tests;

public sealed class DeclineTemplateTests
{
    private static DeclineValues Values(string? organizer = "Max Muster", string body = "Agenda: Punkt 1") => new(
        organizer,
        "Review",
        new DateTimeOffset(2027, 7, 14, 10, 0, 0, TimeSpan.FromHours(2)),
        new DateOnly(2027, 7, 12),
        new DateOnly(2027, 7, 23),
        new DateOnly(2027, 7, 26),
        "Erika Beispiel",
        body);

    [Fact]
    public void Default_text_names_organizer_subject_start_period_and_return()
    {
        var text = DeclineTemplate.Render(DeclineTemplate.Default, Values()).Text;

        Assert.StartsWith("Hallo Max,", text, StringComparison.Ordinal);
        Assert.Contains("«Review» am 14.07.2027 10:00", text, StringComparison.Ordinal);
        Assert.Contains("vom 12.07.2027 bis 23.07.2027", text, StringComparison.Ordinal);
        Assert.Contains("Ab 26.07.2027 bin ich wieder da.", text, StringComparison.Ordinal);
        Assert.EndsWith("Erika Beispiel", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_placeholder_is_replaced()
    {
        var template = string.Join("|", DeclineTemplate.Placeholders.Select(p => "{" + p + "}"));

        var rendered = DeclineTemplate.Render(template, Values());

        Assert.Equal("Max Muster|Max|Muster|Review|14.07.2027 10:00|12.07.2027|23.07.2027|26.07.2027|Erika Beispiel|Erika|Beispiel|Agenda: Punkt 1", rendered.Text);
        Assert.Empty(rendered.Unknown);
    }

    [Fact]
    public void Unknown_placeholders_stay_and_are_reported_once()
    {
        var rendered = DeclineTemplate.Render("Hi {name}, {subject} {name} {Subject}", Values());

        Assert.Equal("Hi {name}, Review {name} {Subject}", rendered.Text);
        Assert.Equal(["name", "Subject"], rendered.Unknown);
        Assert.Equal(["name", "Subject"], DeclineTemplate.UnknownPlaceholders("Hi {name}, {subject} {name} {Subject}"));
    }

    [Theory]
    [InlineData("Max Muster", "Max")]
    [InlineData("Muster, Max", "Max")]
    [InlineData("  Max  ", "Max")]
    [InlineData("max.muster@example.com", "Max")]
    [InlineData(null, "")]
    public void First_name_is_the_first_word_or_the_part_after_the_comma(string? organizer, string expected)
    {
        Assert.Equal(expected, DeclineTemplate.FirstName(organizer));
    }

    [Theory]
    [InlineData("Max Muster", "Muster")]
    [InlineData("Muster, Max", "Muster")]
    [InlineData("Max", "")]
    [InlineData("max.muster@example.com", "Muster")]
    [InlineData(null, "")]
    public void Last_name_is_the_last_word_or_the_part_before_the_comma(string? name, string expected)
    {
        Assert.Equal(expected, DeclineTemplate.LastName(name));
    }

    [Fact]
    public void Names_from_the_directory_win_over_the_display_name()
    {
        // Display names like "Muster Max Abteilung" cannot be split by guessing; the directory knows.
        var values = Values("Muster Max Abteilung") with
        {
            MyName = "erika.beispiel@example.com",
            OrganizerName = new PersonName("Max", "Muster"),
            Me = new PersonName("Erika", "Beispiel"),
        };

        var text = DeclineTemplate.Render("{organizer_first_name}|{organizer_last_name}|{my_first_name}|{my_last_name}|{my_name}", values).Text;

        Assert.Equal("Max|Muster|Erika|Beispiel|Erika Beispiel", text);
    }

    [Fact]
    public void Own_mail_address_as_name_becomes_first_and_last_name()
    {
        var values = Values() with { MyName = "erika.beispiel@example.com" };

        var text = DeclineTemplate.Render("{my_first_name}|{my_last_name}|{my_name}", values).Text;

        Assert.Equal("Erika|Beispiel|Erika Beispiel", text);
    }

    [Fact]
    public void Excerpt_is_cut_to_300_characters_and_whitespace_is_collapsed()
    {
        var body = "Zeile 1\r\n\r\n   Zeile 2 " + new string('x', 400);

        var rendered = DeclineTemplate.Render("{invitation_excerpt}", Values(body: body)).Text;

        Assert.StartsWith("Zeile 1 Zeile 2 xxx", rendered, StringComparison.Ordinal);
        Assert.Equal(301, rendered.Length);
        Assert.EndsWith("…", rendered, StringComparison.Ordinal);
    }

    [Fact]
    public void Default_is_recognised_also_with_other_line_endings()
    {
        Assert.DoesNotContain("\r", DeclineTemplate.Default, StringComparison.Ordinal);
        Assert.True(DeclineTemplate.IsDefault(DeclineTemplate.Default.Replace("\n", "\r\n", StringComparison.Ordinal)));
        Assert.False(DeclineTemplate.IsDefault("Hallo"));
    }

    [Fact]
    public void Default_template_has_only_known_placeholders()
    {
        Assert.Empty(DeclineTemplate.UnknownPlaceholders(DeclineTemplate.Default));
    }
}
