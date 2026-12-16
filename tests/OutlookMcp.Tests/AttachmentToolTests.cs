using System.Text;
using System.Text.Json;
using OutlookMcp.Core;
using OutlookMcp.Core.Policy;
using OutlookMcp.Core.Stores;
using OutlookMcp.Fake;

namespace OutlookMcp.Tests;

/// <summary>outlook_mail_save_attachments through the gate (mail-tools spec, change mail-conversation-attachments).</summary>
public sealed class AttachmentToolTests : IAsyncDisposable
{
    private const string Tool = "outlook_mail_save_attachments";

    private readonly ToolHarness _h = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "save-" + Guid.NewGuid().ToString("N"));

    public AttachmentToolTests()
    {
        Directory.CreateDirectory(Allowed);
    }

    private string Allowed => Path.Combine(_root, "daten");

    private FakeAccount Main => _h.World.Accounts[0];

    private FakeMail Mail(string subject) => Main.Mails.Single(m => m.Subject == subject);

    private void Allow() => _h.Settings.AllowedAttachmentFolders = [Allowed];

    private FakeMail AddMail(params (string Name, byte[] Content)[] files)
    {
        var mail = new FakeMail
        {
            Subject = "Mit Anhang",
            Received = ToolHarness.Now.AddMinutes(-5),
            Attachments = [.. files.Select(f => new MailAttachment(f.Name, f.Content.Length))],
        };
        foreach (var (name, content) in files)
        {
            mail.AttachmentContent[name] = content;
        }

        Main.Mails.Add(mail);
        return mail;
    }

    [Fact]
    public async Task Empty_list_returns_target_not_allowed_and_writes_nothing()
    {
        var code = await _h.ErrorCodeAsync(Tool, new() { ["id"] = Mail("Anfrage 1").Id, ["target_folder"] = Allowed });

        Assert.Equal(ErrorCodes.TargetNotAllowed, code);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Allowed));
    }

    [Fact]
    public async Task Target_outside_the_allowed_folder_writes_nothing()
    {
        Allow();
        var outside = Path.Combine(_root, "other");

        var code = await _h.ErrorCodeAsync(Tool, new() { ["id"] = Mail("Anfrage 1").Id, ["target_folder"] = outside });

        Assert.Equal(ErrorCodes.TargetNotAllowed, code);
        Assert.False(Directory.Exists(outside));
    }

    [Fact]
    public async Task Text_attachment_is_saved_and_its_text_returned()
    {
        Allow();
        var target = Path.Combine(Allowed, "aufgaben", "1", "anhaenge");

        var json = await _h.OkAsync(Tool, new() { ["id"] = Mail("Anfrage 1").Id, ["target_folder"] = target });

        var file = Assert.Single(json.GetProperty("attachments").EnumerateArray());
        var path = file.GetProperty("path").GetString()!;
        Assert.Equal(Path.Combine(Path.GetFullPath(target), FakeWorld.DemoAttachment), path);
        Assert.Equal(FakeWorld.DemoAttachmentText, File.ReadAllText(path));
        Assert.Equal(FakeWorld.DemoAttachmentText, file.GetProperty("text").GetString());
        Assert.False(file.GetProperty("text_truncated").GetBoolean());
        Assert.Equal(Encoding.UTF8.GetByteCount(FakeWorld.DemoAttachmentText), file.GetProperty("size").GetInt64());
    }

    [Fact]
    public async Task Mail_is_unchanged_after_saving()
    {
        Allow();
        var id = Mail("Anfrage 1").Id;
        var before = await _h.OkAsync("outlook_mail_get", new() { ["id"] = id, ["include_body"] = false });

        await _h.OkAsync(Tool, new() { ["id"] = id, ["target_folder"] = Allowed });

        var after = await _h.OkAsync("outlook_mail_get", new() { ["id"] = id, ["include_body"] = false });
        Assert.Equal(before.GetProperty("categories").ToString(), after.GetProperty("categories").ToString());
        Assert.Equal(before.GetProperty("is_read").GetBoolean(), after.GetProperty("is_read").GetBoolean());
        Assert.Equal(before.GetProperty("last_modified").GetString(), after.GetProperty("last_modified").GetString());
    }

    [Fact]
    public async Task Same_name_twice_gets_a_counter_and_the_old_file_stays()
    {
        Allow();
        File.WriteAllText(Path.Combine(Allowed, FakeWorld.DemoAttachment), "old");

        var json = await _h.OkAsync(Tool, new() { ["id"] = Mail("Anfrage 1").Id, ["target_folder"] = Allowed });

        var path = json.GetProperty("attachments")[0].GetProperty("path").GetString()!;
        Assert.Equal("angebot (2).txt", Path.GetFileName(path));
        Assert.Equal("old", File.ReadAllText(Path.Combine(Allowed, FakeWorld.DemoAttachment)));
    }

    [Fact]
    public async Task Names_with_path_parts_are_saved_inside_the_target()
    {
        Allow();
        var mail = AddMail((@"..\..\evil.txt", "x"u8.ToArray()));

        var json = await _h.OkAsync(Tool, new() { ["id"] = mail.Id, ["target_folder"] = Allowed });

        var path = json.GetProperty("attachments")[0].GetProperty("path").GetString()!;
        Assert.Equal(Path.Combine(Path.GetFullPath(Allowed), "evil.txt"), path);
        Assert.False(File.Exists(Path.Combine(_root, "evil.txt")));
    }

    [Fact]
    public async Task Unsupported_type_is_saved_without_text_and_text_can_be_switched_off()
    {
        Allow();
        var mail = AddMail(("archiv.zip", [0x50, 0x4B, 0x03, 0x04]), ("notiz.md", "# Titel"u8.ToArray()));

        var json = await _h.OkAsync(Tool, new() { ["id"] = mail.Id, ["target_folder"] = Allowed });
        var zip = json.GetProperty("attachments")[0];
        var md = json.GetProperty("attachments")[1];
        var without = await _h.OkAsync(Tool, new() { ["id"] = mail.Id, ["target_folder"] = Allowed, ["extract_text"] = false });

        Assert.True(File.Exists(zip.GetProperty("path").GetString()));
        Assert.Equal(JsonValueKind.Null, zip.GetProperty("text").ValueKind);
        Assert.Equal("# Titel", md.GetProperty("text").GetString());
        Assert.All(without.GetProperty("attachments").EnumerateArray(), a => Assert.Equal(JsonValueKind.Null, a.GetProperty("text").ValueKind));
    }

    [Fact]
    public async Task Long_text_is_cut_at_max_chars()
    {
        Allow();
        var mail = AddMail(("lang.txt", Encoding.UTF8.GetBytes(new string('a', 500))));

        var json = await _h.OkAsync(Tool, new() { ["id"] = mail.Id, ["target_folder"] = Allowed, ["max_chars"] = 100 });

        var file = json.GetProperty("attachments")[0];
        Assert.Equal(100, file.GetProperty("text").GetString()!.Length);
        Assert.True(file.GetProperty("text_truncated").GetBoolean());
    }

    [Fact]
    public async Task Only_named_attachments_are_saved()
    {
        Allow();
        var mail = AddMail(("a.txt", "A"u8.ToArray()), ("b.txt", "B"u8.ToArray()));

        var json = await _h.OkAsync(Tool, new() { ["id"] = mail.Id, ["target_folder"] = Allowed, ["names"] = new[] { "B.TXT", "c.txt" } });

        var files = json.GetProperty("attachments").EnumerateArray().ToList();
        Assert.Equal("b.txt", files[0].GetProperty("name").GetString());
        Assert.Equal("not_found", files.Single(f => f.GetProperty("name").GetString() == "c.txt").GetProperty("skipped_reason").GetString());
        Assert.False(File.Exists(Path.Combine(Allowed, "a.txt")));
    }

    [Fact]
    public async Task Attachments_over_25_mb_are_skipped()
    {
        Allow();
        var mail = new FakeMail { Subject = "Gross", Attachments = [new MailAttachment("film.mp4", 26L * 1024 * 1024)] };
        Main.Mails.Add(mail);

        var json = await _h.OkAsync(Tool, new() { ["id"] = mail.Id, ["target_folder"] = Allowed });

        var file = json.GetProperty("attachments")[0];
        Assert.Equal("too_large", file.GetProperty("skipped_reason").GetString());
        Assert.Empty(Directory.EnumerateFiles(Allowed));
    }

    [Fact]
    public async Task First_use_asks_for_approval_before_writing()
    {
        Allow();
        _h.Approvals.Answer = OutlookMcp.Core.Tools.ApprovalAnswer.Denied;

        var code = await _h.ErrorCodeAsync(Tool, new() { ["id"] = Mail("Anfrage 1").Id, ["target_folder"] = Allowed });

        Assert.Equal(ErrorCodes.DeniedByUser, code);
        Assert.Equal([Tool], _h.Approvals.Requests.Select(r => r.Tool));
        Assert.Empty(Directory.EnumerateFiles(Allowed));
    }

    [Fact]
    public async Task Allowed_by_the_owner_runs_without_asking_also_in_read_only_mode()
    {
        Allow();
        _h.Settings.ReadOnly = true;
        _h.Settings.Rights.Tools[Tool] = RightLevel.Allowed;
        _h.Republish();

        await _h.OkAsync(Tool, new() { ["id"] = Mail("Anfrage 1").Id, ["target_folder"] = Allowed });

        Assert.Empty(_h.Approvals.Requests);
        Assert.Single(Directory.EnumerateFiles(Allowed));
    }

    [Fact]
    public async Task Audit_names_file_size_and_path_but_never_the_text()
    {
        Allow();

        await _h.OkAsync(Tool, new() { ["id"] = Mail("Anfrage 1").Id, ["target_folder"] = Allowed });

        var entry = Assert.Single(_h.Audit.Entries, e => e.Tool == Tool);
        using var audit = JsonDocument.Parse(entry.Parameters);
        var saved = Assert.Single(audit.RootElement.GetProperty("saved").EnumerateArray());
        Assert.Equal(FakeWorld.DemoAttachment, saved.GetProperty("name").GetString());
        Assert.True(saved.GetProperty("text_extracted").GetBoolean());
        Assert.EndsWith(FakeWorld.DemoAttachment, saved.GetProperty("path").GetString(), StringComparison.Ordinal);
        Assert.True(saved.GetProperty("size").GetInt64() > 0);
        Assert.DoesNotContain("Angebot 4711", entry.Parameters, StringComparison.Ordinal);
    }

    public async ValueTask DisposeAsync()
    {
        await _h.DisposeAsync();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
