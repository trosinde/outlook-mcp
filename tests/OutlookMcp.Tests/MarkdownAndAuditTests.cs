using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Text;

namespace OutlookMcp.Tests;

public class MarkdownTests
{
    [Fact]
    public void Markdown_becomes_html()
    {
        var html = MarkdownToHtml.Convert("Hallo **Welt**\n\n- eins\n- zwei\n\n| a | b |\n|---|---|\n| 1 | 2 |");

        Assert.Contains("<strong>Welt</strong>", html, StringComparison.Ordinal);
        Assert.Contains("<li>eins</li>", html, StringComparison.Ordinal);
        Assert.Contains("<table>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Raw_html_in_the_input_is_shown_not_executed()
    {
        var html = MarkdownToHtml.Convert("""Text <span style="display:none">secret</span> <script>alert(1)</script>""");

        Assert.DoesNotContain("<span", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.Ordinal);
        Assert.Contains("&lt;span", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_input_gives_empty_output_and_plain_text_drops_markup()
    {
        Assert.Equal(string.Empty, MarkdownToHtml.Convert(" "));
        Assert.Equal(string.Empty, MarkdownToHtml.ToPlainText(null));
        Assert.Equal("Hallo Welt", MarkdownToHtml.ToPlainText("Hallo **Welt**"));
    }
}

public sealed class SqliteAuditLogTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), "audit-" + Guid.NewGuid().ToString("N"), "audit.db");
    private static readonly DateTimeOffset T0 = new(2026, 11, 12, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Entries_are_written_and_read_newest_first()
    {
        using var log = new SqliteAuditLog(_db);
        await log.WriteAsync(new AuditEntry(T0, "Claude Code", "outlook_mail_list", "{}", "ok", ApprovalSource.Policy, 12), TestContext.Current.CancellationToken);
        await log.WriteAsync(new AuditEntry(T0.AddMinutes(1), "OpenCode", "outlook_mail_send", "{\"to\":1}", "DENIED_BY_USER", ApprovalSource.DeniedByUser, 3), TestContext.Current.CancellationToken);

        var entries = await log.ReadAsync(T0.AddDays(-1), 10, TestContext.Current.CancellationToken);

        Assert.Equal(["outlook_mail_send", "outlook_mail_list"], entries.Select(e => e.Tool));
        Assert.Equal(ApprovalSource.DeniedByUser, entries[0].Approval);
        Assert.Equal(T0.AddMinutes(1), entries[0].Time);
        Assert.Equal("OpenCode", entries[0].Client);
    }

    [Fact]
    public async Task Retention_deletes_only_older_entries()
    {
        using var log = new SqliteAuditLog(_db);
        await log.WriteAsync(new AuditEntry(T0.AddDays(-31), "c", "outlook_mail_list", "{}", "ok", ApprovalSource.Policy, 1), TestContext.Current.CancellationToken);
        await log.WriteAsync(new AuditEntry(T0, "c", "outlook_mail_get", "{}", "ok", ApprovalSource.Policy, 1), TestContext.Current.CancellationToken);

        var removed = await log.DeleteOlderThanAsync(T0.AddDays(-30), TestContext.Current.CancellationToken);

        Assert.Equal(1, removed);
        Assert.Equal("outlook_mail_get", Assert.Single(await log.ReadAsync(T0.AddDays(-60), 10, TestContext.Current.CancellationToken)).Tool);
    }

    [Fact]
    public async Task Database_survives_reopening()
    {
        using (var log = new SqliteAuditLog(_db))
        {
            await log.WriteAsync(new AuditEntry(T0, "c", "outlook_mail_list", "{}", "ok", ApprovalSource.Policy, 1), TestContext.Current.CancellationToken);
        }

        using var again = new SqliteAuditLog(_db);
        Assert.Single(await again.ReadAsync(T0.AddDays(-1), 10, TestContext.Current.CancellationToken));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        var dir = Path.GetDirectoryName(_db)!;
        if (Directory.Exists(dir))
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
