using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Policy;

namespace OutlookMcp.Tests;

public class PolicyTests
{
    private readonly AppSettings _settings = new();

    private PolicyEngine Engine() => new(() => _settings);

    [Theory]
    [InlineData("outlook_mail_list", RightLevel.Allowed)]
    [InlineData("outlook_mail_create_draft", RightLevel.Allowed)]
    [InlineData("outlook_mail_set_category", RightLevel.Allowed)]
    [InlineData("outlook_mail_send", RightLevel.Ask)]
    [InlineData("outlook_mail_reply", RightLevel.Ask)]
    [InlineData("outlook_mail_delete", RightLevel.Ask)]
    [InlineData("outlook_calendar_create", RightLevel.Allowed)]
    [InlineData("outlook_calendar_update", RightLevel.Allowed)]
    [InlineData("outlook_calendar_create_meeting", RightLevel.Ask)]
    [InlineData("outlook_calendar_cancel", RightLevel.Ask)]
    [InlineData("outlook_calendar_decline", RightLevel.Ask)]
    [InlineData("outlook_calendar_delete", RightLevel.Ask)]
    [InlineData("outlook_calendar_delete_safe", RightLevel.Ask)]
    [InlineData("outlook_mail_save_attachments", RightLevel.Ask)]
    public void Defaults_follow_spec_section_4(string tool, RightLevel expected)
    {
        Assert.Equal(expected, Engine().Level(tool));
    }

    [Fact]
    public void All_25_tools_have_a_group()
    {
        Assert.Equal(25, ToolInfos.All.Count);
        Assert.Equal(25, ToolInfos.All.Select(t => t.Name).Distinct().Count());
        Assert.Equal(9, ToolInfos.All.Count(t => !t.Changes));
    }

    [Fact]
    public void Saving_attachments_asks_by_default_even_when_mail_reading_is_allowed_and_stays_in_read_only()
    {
        _settings.Rights.Groups[ToolGroup.MailRead] = RightLevel.Allowed;
        _settings.ReadOnly = true;

        Assert.Equal(RightLevel.Ask, Engine().Level(ToolInfos.SaveAttachments));
        Assert.True(Engine().IsOffered(ToolInfos.SaveAttachments));
        Assert.Equal(ToolGroup.MailRead, ToolInfos.Get(ToolInfos.SaveAttachments).Group);
    }

    [Fact]
    public void Owner_can_allow_saving_attachments()
    {
        _settings.Rights.Tools[ToolInfos.SaveAttachments] = RightLevel.Allowed;

        Assert.Equal(PolicyDecision.Allowed, Engine().Decide(ToolInfos.SaveAttachments));
    }

    [Fact]
    public void Tool_override_wins_over_its_group()
    {
        _settings.Rights.Groups[ToolGroup.MailSend] = RightLevel.Allowed;
        _settings.Rights.Tools["outlook_mail_reply"] = RightLevel.Blocked;

        Assert.Equal(RightLevel.Allowed, Engine().Level("outlook_mail_send"));
        Assert.Equal(RightLevel.Blocked, Engine().Level("outlook_mail_reply"));
        Assert.False(Engine().IsOffered("outlook_mail_reply"));
    }

    [Fact]
    public void Read_only_blocks_every_changing_tool_and_nothing_else()
    {
        _settings.ReadOnly = true;
        var engine = Engine();

        Assert.All(ToolInfos.All, t => Assert.Equal(!t.Changes, engine.IsOffered(t.Name)));
    }

    [Fact]
    public void Read_only_also_overrides_allowed_tool_overrides()
    {
        _settings.ReadOnly = true;
        _settings.Rights.Tools["outlook_mail_create_draft"] = RightLevel.Allowed;

        Assert.Equal(RightLevel.Blocked, Engine().Level("outlook_mail_create_draft"));
    }

    [Fact]
    public void Update_asks_only_when_others_are_affected()
    {
        var engine = Engine();

        Assert.Equal(PolicyDecision.Allowed, engine.Decide("outlook_calendar_update", othersAffected: false));
        Assert.Equal(PolicyDecision.Ask, engine.Decide("outlook_calendar_update", othersAffected: true));
    }

    [Fact]
    public void Session_exception_turns_ask_into_allowed_until_cleared()
    {
        var engine = Engine();

        engine.AllowForSession("outlook_mail_send");

        Assert.Equal(PolicyDecision.AllowedBySession, engine.Decide("outlook_mail_send"));
        Assert.Equal(PolicyDecision.Ask, engine.Decide("outlook_mail_reply"));
        Assert.Equal(1, engine.SessionExceptions);
        engine.ClearSessionExceptions();
        Assert.Equal(PolicyDecision.Ask, engine.Decide("outlook_mail_send"));
    }

    [Fact]
    public void Session_exception_does_not_unblock()
    {
        _settings.Rights.Tools["outlook_mail_send"] = RightLevel.Blocked;
        var engine = Engine();

        engine.AllowForSession("outlook_mail_send");

        Assert.Equal(PolicyDecision.Blocked, engine.Decide("outlook_mail_send"));
    }

    [Fact]
    public void Unknown_tools_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => Engine().Level("outlook_mail_explode"));
        Assert.Throws<ArgumentException>(() => Engine().AllowForSession("nope"));
        Assert.False(ToolInfos.TryGet("nope", out _));
    }
}
