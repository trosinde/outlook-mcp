using System.Text.Json.Nodes;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Policy;

namespace OutlookMcp.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "settings-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTime _time = new();

    private string File => Path.Combine(_dir, "settings.json");

    [Fact]
    public void First_start_creates_the_file_with_spec_defaults()
    {
        var settings = new SettingsStore(File, _time).Load();

        Assert.True(System.IO.File.Exists(File));
        Assert.Equal(AppSettings.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.Equal(120, settings.ApprovalTimeoutSeconds);
        Assert.Equal(30, settings.AuditRetentionDays);
        Assert.False(settings.ReadOnly);
        Assert.Equal("com", settings.Adapter);
    }

    [Fact]
    public void New_file_has_no_attachment_folder_and_asks_before_saving_attachments()
    {
        var settings = new SettingsStore(File, _time).Load();

        Assert.Empty(settings.AllowedAttachmentFolders);
        Assert.Equal(RightLevel.Ask, settings.Rights.Tools[ToolInfos.SaveAttachments]);
        var json = JsonNode.Parse(System.IO.File.ReadAllText(File))!;
        Assert.Empty(json["allowed_attachment_folders"]!.AsArray());
        Assert.Equal("ask", json["rights"]!["tools"]![ToolInfos.SaveAttachments]!.GetValue<string>());
    }

    [Fact]
    public void Schema_2_file_gets_the_folder_list_and_the_default_level_but_keeps_its_own()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, """{ "schema_version": 2, "rights": { "groups": {}, "tools": { "outlook_mail_send": "allowed" } }, "later": 1 }""");

        var settings = new SettingsStore(File, _time).Load();

        Assert.Empty(settings.AllowedAttachmentFolders);
        Assert.Equal(RightLevel.Ask, settings.Rights.Tools[ToolInfos.SaveAttachments]);
        Assert.Equal(RightLevel.Allowed, settings.Rights.Tools["outlook_mail_send"]);
        var json = JsonNode.Parse(System.IO.File.ReadAllText(File))!;
        Assert.Equal(3, json["schema_version"]!.GetValue<int>());
        Assert.Equal(1, json["later"]!.GetValue<int>());
    }

    [Fact]
    public void Owner_choice_for_saving_attachments_survives_the_migration()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, """{ "schema_version": 2, "rights": { "tools": { "outlook_mail_save_attachments": "allowed" } } }""");

        var settings = new SettingsStore(File, _time).Load();

        Assert.Equal(RightLevel.Allowed, settings.Rights.Tools[ToolInfos.SaveAttachments]);
    }

    [Fact]
    public void Allowed_folders_are_saved_and_read_back()
    {
        var store = new SettingsStore(File, _time);
        store.Load();

        store.Update(s => s.AllowedAttachmentFolders = [Path.Combine(_dir, "daten")]);

        Assert.Equal([Path.Combine(_dir, "daten")], new SettingsStore(File, _time).Load().AllowedAttachmentFolders);
    }

    [Fact]
    public void Update_is_saved_and_read_back()
    {
        var store = new SettingsStore(File, _time);
        store.Load();

        store.Update(s =>
        {
            s.ReadOnly = true;
            s.Rights.Groups[ToolGroup.MailSend] = RightLevel.Blocked;
            s.Rights.Tools["outlook_mail_reply"] = RightLevel.Ask;
        });
        var again = new SettingsStore(File, _time).Load();

        Assert.True(again.ReadOnly);
        Assert.Equal(RightLevel.Blocked, again.Rights.Groups[ToolGroup.MailSend]);
        Assert.Equal(RightLevel.Ask, again.Rights.Tools["outlook_mail_reply"]);
        Assert.Contains("\"mail_send\": \"blocked\"", System.IO.File.ReadAllText(File), StringComparison.Ordinal);
    }

    [Fact]
    public void Update_raises_changed_and_leaves_no_temp_files()
    {
        var store = new SettingsStore(File, _time);
        store.Load();
        var raised = 0;
        store.Changed += (_, _) => raised++;

        store.Update(s => s.ApprovalTimeoutSeconds = 60);

        Assert.Equal(1, raised);
        Assert.Equal(["settings.json"], Directory.GetFiles(_dir).Select(Path.GetFileName));
    }

    [Fact]
    public void Unknown_keys_survive_a_save()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, """{ "schema_version": 1, "future_option": { "a": 1 }, "rights": { "groups": {}, "tools": {}, "later": true } }""");
        var store = new SettingsStore(File, _time);
        store.Load();

        store.Update(s => s.ReadOnly = true);

        var json = JsonNode.Parse(System.IO.File.ReadAllText(File))!;
        Assert.Equal(1, json["future_option"]?["a"]?.GetValue<int>());
        Assert.True(json["rights"]?["later"]?.GetValue<bool>());
        Assert.True(json["read_only"]?.GetValue<bool>());
    }

    [Fact]
    public void Old_file_without_version_is_migrated()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, """{ "read_only": true }""");

        var settings = new SettingsStore(File, _time).Load();

        Assert.True(settings.ReadOnly);
        Assert.Equal(AppSettings.CurrentSchemaVersion, JsonNode.Parse(System.IO.File.ReadAllText(File))!["schema_version"]!.GetValue<int>());
    }

    [Fact]
    public void File_without_vacation_section_means_helper_off_with_defaults()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, """{ "schema_version": 1, "read_only": false }""");

        var settings = new SettingsStore(File, _time).Load();

        Assert.Equal(VacationMode.Off, settings.VacationDecline.Mode);
        Assert.Equal("Ferien", Assert.Single(settings.VacationDecline.Rules).Value);
        Assert.Null(settings.VacationDecline.Template);
        Assert.True(settings.VacationDecline.UsesDefaultTemplate);
        Assert.Equal(90, settings.VacationDecline.LookAheadDays);
        Assert.Equal(15, settings.VacationDecline.IntervalMinutes);
        Assert.Equal(AppSettings.CurrentSchemaVersion, JsonNode.Parse(System.IO.File.ReadAllText(File))!["schema_version"]!.GetValue<int>());
    }

    [Fact]
    public void Vacation_section_is_saved_in_snake_case()
    {
        var store = new SettingsStore(File, _time);
        store.Load();

        store.Update(s =>
        {
            s.VacationDecline.Mode = VacationMode.ReportOnly;
            s.VacationDecline.Rules.Add(new VacationRule { Kind = VacationRuleKind.Tag, Value = "#ferien", AllDayOnly = true });
        });
        var json = JsonNode.Parse(System.IO.File.ReadAllText(File))!["vacation_decline"]!;
        var again = new SettingsStore(File, _time).Load().VacationDecline;

        Assert.Equal("report_only", json["mode"]!.GetValue<string>());
        Assert.Equal("tag", json["rules"]![1]!["kind"]!.GetValue<string>());
        Assert.True(json["rules"]![1]!["all_day_only"]!.GetValue<bool>());
        Assert.Equal(VacationMode.ReportOnly, again.Mode);
        Assert.Equal(2, again.Rules.Count);
    }

    [Fact]
    public void Broken_file_is_kept_as_backup_and_defaults_are_used()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, "{ this is not json");
        var store = new SettingsStore(File, _time);

        var settings = store.Load();

        Assert.False(settings.ReadOnly);
        Assert.NotNull(store.BrokenBackup);
        Assert.Equal("{ this is not json", System.IO.File.ReadAllText(store.BrokenBackup!));
        Assert.Contains(".broken-2026", store.BrokenBackup, StringComparison.Ordinal);
    }

    [Fact]
    public void Current_is_a_copy()
    {
        var store = new SettingsStore(File, _time);
        store.Load();

        store.Current.ReadOnly = true;

        Assert.False(store.Current.ReadOnly);
    }

    [Theory]
    [InlineData(5, 10)]
    [InlineData(120, 120)]
    [InlineData(99_999, 3600)]
    public void Approval_timeout_is_kept_in_a_sane_range(int seconds, int expected)
    {
        Assert.Equal(TimeSpan.FromSeconds(expected), new AppSettings { ApprovalTimeoutSeconds = seconds }.ApprovalTimeout);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
