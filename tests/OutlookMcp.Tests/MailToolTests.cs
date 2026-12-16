using OutlookMcp.Core;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Tools;

namespace OutlookMcp.Tests;

public sealed class MailToolTests : IAsyncDisposable
{
    private readonly ToolHarness _h = new();

    [Fact]
    public async Task All_25_tools_are_offered_and_reading_ones_are_marked_read_only()
    {
        var client = await _h.ConnectAsync();

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(ToolCatalog.AllToolNames.Order(), tools.Select(t => t.Name).Order());
        Assert.Equal(25, tools.Count);
        // Saving attachments changes nothing in Outlook but writes files, so it is not marked read-only.
        Assert.All(tools.Where(t => ToolCatalog.ReadToolNames.Contains(t.Name) && t.Name != "outlook_mail_save_attachments"),
            t => Assert.True(t.ProtocolTool.Annotations?.ReadOnlyHint));
        Assert.False(tools.Single(t => t.Name == "outlook_mail_save_attachments").ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.All(tools.Where(t => t.Name is "outlook_mail_send" or "outlook_mail_delete" or "outlook_calendar_cancel"),
            t => Assert.True(t.ProtocolTool.Annotations?.DestructiveHint));
    }

    [Fact]
    public async Task Accounts_hide_shared_mailboxes_of_other_people()
    {
        var json = await _h.OkAsync("outlook_mail_list_accounts");

        var names = json.EnumerateArray().Select(a => a.GetProperty("name").GetString()).ToList();
        Assert.Equal(["Postfach Test", "Archiv"], names);
        Assert.Equal("exchange", json[0].GetProperty("type").GetString());
        Assert.True(json[0].GetProperty("is_default").GetBoolean());
        Assert.Equal("data_file", json[1].GetProperty("type").GetString());
    }

    [Fact]
    public async Task List_defaults_to_inbox_of_default_account_newest_first_in_local_time()
    {
        var json = await _h.OkAsync("outlook_mail_list");

        var items = json.GetProperty("items");
        Assert.Equal(8, items.GetArrayLength());
        Assert.Equal("Anfrage 1", items[0].GetProperty("subject").GetString());
        Assert.Equal("2026-11-12T08:00:00+01:00", items[0].GetProperty("received").GetString());
        Assert.Equal("Test/Plus1", json.GetProperty("time_zone").GetString());
        Assert.Equal("Postfach Test", json.GetProperty("account").GetString());
        Assert.False(json.GetProperty("has_more").GetBoolean());
    }

    [Fact]
    public async Task Newest_five_of_a_category_in_the_inbox()
    {
        var json = await _h.OkAsync("outlook_mail_list", new() { ["category"] = "kunde", ["folder"] = "inbox", ["limit"] = 5 });

        var subjects = json.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("subject").GetString()).ToList();
        Assert.Equal(["Anfrage 2", "Anfrage 4", "Anfrage 6", "Anfrage 8"], subjects);
        Assert.All(json.GetProperty("items").EnumerateArray(), i => Assert.Equal("Kunde", i.GetProperty("categories")[0].GetString()));
    }

    [Fact]
    public async Task Limit_reports_more_results()
    {
        var json = await _h.OkAsync("outlook_mail_list", new() { ["limit"] = 3 });

        Assert.Equal(3, json.GetProperty("items").GetArrayLength());
        Assert.True(json.GetProperty("has_more").GetBoolean());
    }

    [Fact]
    public async Task Limit_above_500_is_capped()
    {
        var json = await _h.OkAsync("outlook_mail_list", new() { ["limit"] = 10_000 });

        Assert.Equal(8, json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Since_without_offset_is_local_time()
    {
        // 06:30 local = 05:30 UTC: mails received 08:00, 07:00, 06:00 UTC... only those at or after 05:30 UTC.
        var json = await _h.OkAsync("outlook_mail_list", new() { ["since"] = "2026-11-12T06:30" });

        Assert.Equal(2, json.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("since", "yesterday-ish")]
    [InlineData("sort", "subject")]
    [InlineData("limit", 0)]
    [InlineData("offset", -1)]
    public async Task Bad_parameters_are_invalid_argument(string name, object value)
    {
        Assert.Equal(ErrorCodes.InvalidArgument, await _h.ErrorCodeAsync("outlook_mail_list", new() { [name] = value }));
    }

    [Fact]
    public async Task Account_can_be_named_by_address_or_name()
    {
        var byAddress = await _h.OkAsync("outlook_mail_list", new() { ["account"] = "TEST@example.com" });
        var byName = await _h.OkAsync("outlook_mail_list", new() { ["account"] = "Postfach Test", ["folder"] = "sent" });

        Assert.Equal(8, byAddress.GetProperty("items").GetArrayLength());
        Assert.Equal("Antwort", byName.GetProperty("items")[0].GetProperty("subject").GetString());
    }

    [Fact]
    public async Task Shared_mailbox_of_another_person_is_not_found()
    {
        Assert.Equal(ErrorCodes.NotFound, await _h.ErrorCodeAsync("outlook_mail_list", new() { ["account"] = "Postfach Team" }));
    }

    [Fact]
    public async Task Mail_in_hidden_account_is_not_found_by_id()
    {
        var hidden = _h.World.Accounts.Single(a => a.Info.Kind == AccountKind.Shared).Mails[0].Id;

        Assert.Equal(ErrorCodes.NotFound, await _h.ErrorCodeAsync("outlook_mail_get", new() { ["id"] = hidden }));
    }

    [Fact]
    public async Task Get_returns_body_as_markdown()
    {
        var id = (await _h.OkAsync("outlook_mail_list", new() { ["limit"] = 1 })).GetProperty("items")[0].GetProperty("id").GetString();

        var mail = await _h.OkAsync("outlook_mail_get", new() { ["id"] = id });

        Assert.Equal("Hallo, das ist **Anfrage 1**.", mail.GetProperty("body").GetString());
        Assert.False(mail.GetProperty("body_truncated").GetBoolean());
        Assert.Equal("test@example.com", mail.GetProperty("to")[0].GetProperty("address").GetString());
    }

    [Fact]
    public async Task Get_cuts_long_bodies_and_says_so()
    {
        var id = (await _h.OkAsync("outlook_mail_list", new() { ["limit"] = 1 })).GetProperty("items")[0].GetProperty("id").GetString();

        var mail = await _h.OkAsync("outlook_mail_get", new() { ["id"] = id, ["max_body_chars"] = 5 });

        Assert.Equal("Hallo", mail.GetProperty("body").GetString());
        Assert.True(mail.GetProperty("body_truncated").GetBoolean());
    }

    [Fact]
    public async Task Get_without_body_leaves_it_out()
    {
        var id = (await _h.OkAsync("outlook_mail_list", new() { ["limit"] = 1 })).GetProperty("items")[0].GetProperty("id").GetString();

        var mail = await _h.OkAsync("outlook_mail_get", new() { ["id"] = id, ["include_body"] = false });

        Assert.False(mail.TryGetProperty("body", out _));
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData(" ")]
    public async Task Get_with_unknown_or_empty_id_fails(string id)
    {
        var code = await _h.ErrorCodeAsync("outlook_mail_get", new() { ["id"] = id });

        Assert.Contains(code, new[] { ErrorCodes.NotFound, ErrorCodes.InvalidArgument });
    }

    [Fact]
    public async Task Categories_with_counts_include_orphans()
    {
        var json = await _h.OkAsync("outlook_mail_list_categories", new() { ["include_counts"] = true });

        var categories = json.GetProperty("categories").EnumerateArray().ToDictionary(c => c.GetProperty("name").GetString()!);
        Assert.Equal("red", categories["Kunde"].GetProperty("color").GetString());
        Assert.Equal("Ctrl+F2", categories["Kunde"].GetProperty("shortcut_key").GetString());
        Assert.Equal(4, categories["Kunde"].GetProperty("count").GetInt32());
        Assert.Equal(0, categories["Intern"].GetProperty("count").GetInt32());
        Assert.False(categories["Alt"].GetProperty("in_master_list").GetBoolean());
    }

    [Fact]
    public async Task Categories_without_counts_have_no_count_field()
    {
        var json = await _h.OkAsync("outlook_mail_list_categories");

        Assert.All(json.GetProperty("categories").EnumerateArray(), c => Assert.False(c.TryGetProperty("count", out _)));
    }

    [Fact]
    public async Task Closed_outlook_is_a_clear_error()
    {
        _h.World.FailWith = ErrorCodes.OutlookNotRunning;

        Assert.Equal(ErrorCodes.OutlookNotRunning, await _h.ErrorCodeAsync("outlook_mail_list"));

        _h.World.FailWith = null;
        await _h.OkAsync("outlook_mail_list");
    }

    [Fact]
    public async Task List_and_get_return_conversation_id_and_change_time_in_local_time()
    {
        var list = await _h.OkAsync("outlook_mail_list", new() { ["limit"] = 1 });
        var item = list.GetProperty("items")[0];
        var mail = await _h.OkAsync("outlook_mail_get", new() { ["id"] = item.GetProperty("id").GetString(), ["include_body"] = false });

        Assert.Equal("C0NV01", item.GetProperty("conversation_id").GetString());
        Assert.Equal("2026-11-12T08:00:00+01:00", item.GetProperty("last_modified").GetString());
        Assert.Equal("C0NV01", mail.GetProperty("conversation_id").GetString());
        Assert.Equal(item.GetProperty("last_modified").GetString(), mail.GetProperty("last_modified").GetString());
    }

    [Fact]
    public async Task Category_change_raises_last_modified()
    {
        var id = _h.World.Accounts[0].Mails.Single(m => m.Subject == "Anfrage 3").Id;
        var before = (await _h.OkAsync("outlook_mail_get", new() { ["id"] = id, ["include_body"] = false })).GetProperty("last_modified").GetDateTimeOffset();

        await _h.OkAsync("outlook_mail_set_category", new() { ["id"] = id, ["add"] = new[] { "Intern" } });

        var after = (await _h.OkAsync("outlook_mail_get", new() { ["id"] = id, ["include_body"] = false })).GetProperty("last_modified").GetDateTimeOffset();
        Assert.True(after > before, $"{after:o} is not later than {before:o}");
    }

    [Fact]
    public async Task Reply_keeps_the_conversation_id()
    {
        var original = _h.World.Accounts[0].Mails.Single(m => m.Subject == "Anfrage 2");

        await _h.OkAsync("outlook_mail_reply", new() { ["id"] = original.Id, ["body"] = "Danke." });

        var sent = await _h.OkAsync("outlook_mail_list", new() { ["folder"] = "sent", ["subject_contains"] = "AW: Anfrage 2" });
        Assert.Equal(original.ConversationId, sent.GetProperty("items")[0].GetProperty("conversation_id").GetString());
    }

    public ValueTask DisposeAsync() => _h.DisposeAsync();
}
