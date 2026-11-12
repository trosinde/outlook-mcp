using OutlookMcp.Core;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Text;

namespace OutlookMcp.Tests;

public class TextTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    [Theory]
    [InlineData("2026-11-12T09:00", "2026-11-12T09:00:00+01:00")]
    [InlineData("2026-07-12T09:00", "2026-07-12T09:00:00+02:00")]
    [InlineData("2026-11-12", "2026-11-12T00:00:00+01:00")]
    [InlineData("2026-11-12T09:00:00Z", "2026-11-12T09:00:00+00:00")]
    [InlineData("2026-11-12T09:00:00+05:30", "2026-11-12T09:00:00+05:30")]
    [InlineData(" 2026-11-12 09:15 ", "2026-11-12T09:15:00+01:00")]
    public void Dates_are_iso_8601_and_local_without_offset(string input, string expected)
    {
        Assert.Equal(DateTimeOffset.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), DateInput.Parse(input, Berlin, "start"));
    }

    [Theory]
    [InlineData("12.11.2026")]
    [InlineData("tomorrow")]
    [InlineData("2026-03-29T02:30")] // does not exist in Berlin (clock change)
    public void Bad_dates_are_invalid_argument(string input)
    {
        var error = Assert.Throws<OutlookException>(() => DateInput.Parse(input, Berlin, "start"));

        Assert.Equal(ErrorCodes.InvalidArgument, error.Code);
        Assert.Contains("start", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Optional_date_may_be_empty()
    {
        Assert.Null(DateInput.ParseOptional(" ", Berlin, "since"));
    }

    [Fact]
    public void Zone_name_is_iana()
    {
        Assert.Equal("Europe/Berlin", TimeZones.Name(Berlin));
    }

    [Theory]
    [InlineData(null, 50)]
    [InlineData(1, 1)]
    [InlineData(500, 500)]
    [InlineData(501, 500)]
    public void Limits_default_and_cap(int? input, int expected)
    {
        Assert.Equal(expected, Limits.Normalize(input));
    }

    [Fact]
    public void Limits_reject_zero_and_negative_offset()
    {
        Assert.Throws<OutlookException>(() => Limits.Normalize(0));
        Assert.Throws<OutlookException>(() => Limits.NormalizeOffset(-1));
        Assert.Equal(0, Limits.NormalizeOffset(null));
    }

    [Fact]
    public void Outlook_html_becomes_markdown_without_styles()
    {
        const string html = "<html><head><style>p{color:red}</style></head><body><!--[if mso]>x<![endif]-->" +
                            "<p>Hallo <b>Welt</b></p><ul><li>eins</li><li>zwei</li></ul><p><a href=\"https://example.com\">Link</a></p></body></html>";

        var md = BodyText.ToMarkdown(html, BodyFormat.Html);

        Assert.DoesNotContain("color", md, StringComparison.Ordinal);
        Assert.Contains("Hallo **Welt**", md, StringComparison.Ordinal);
        Assert.Contains("- eins", md, StringComparison.Ordinal);
        Assert.Contains("[Link](https://example.com)", md, StringComparison.Ordinal);
    }

    [Fact]
    public void Plain_text_is_kept_with_normalized_lines()
    {
        Assert.Equal("a\n\nb", BodyText.ToMarkdown("a\r\n\r\n\r\n\r\nb ", BodyFormat.Text));
        Assert.Equal(string.Empty, BodyText.ToMarkdown(null, BodyFormat.Html));
    }

    [Fact]
    public void Limit_cuts_and_reports()
    {
        Assert.Equal(("abc", true), BodyText.Limit("abcdef", 3));
        Assert.Equal(("abc", false), BodyText.Limit("abc", 3));
        Assert.Throws<OutlookException>(() => BodyText.Limit("abc", 0));
    }

    [Fact]
    public void Shared_mailboxes_are_hidden_by_default()
    {
        var visibility = new AccountVisibility();

        Assert.False(visibility.IsMailVisible(new MailAccount("s", "Team", null, AccountKind.Shared, false)));
        Assert.True(visibility.IsMailVisible(new MailAccount("e", "Ich", null, AccountKind.Exchange, true)));
        Assert.True(visibility.IsCalendarVisible(new MailAccount("p", "Archiv", null, AccountKind.DataFile, false)));
    }

    [Fact]
    public void Outlook_exception_carries_code()
    {
        Assert.Equal(ErrorCodes.NotFound, OutlookException.NotFound("Mail").Code);
        Assert.Equal(ErrorCodes.OutlookNotRunning, new OutlookException().Code);
        Assert.Equal(ErrorCodes.OutlookNotRunning, new OutlookException("x", new InvalidOperationException()).Code);
        Assert.Throws<ArgumentException>(() => new OutlookException(" ", "x"));
    }
}
