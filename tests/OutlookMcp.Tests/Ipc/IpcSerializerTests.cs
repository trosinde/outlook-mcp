using System.Text.Json;
using OutlookMcp.Core.Ipc;
using Shouldly;

namespace OutlookMcp.Tests.Ipc;

public class IpcSerializerTests
{
    public static TheoryData<IpcMessage, string> Messages => new()
    {
        { new HelloMessage("claude-code", "2.1.0", 4711, "2.0.0"), "hello" },
        {
            new ToolEventMessage(
                new DateTimeOffset(2026, 11, 11, 14, 21, 7, TimeSpan.FromHours(1)),
                "claude-code",
                "outlook_mail_send",
                "Postfach",
                new Dictionary<string, string?> { ["to"] = "1 Empfänger", ["body"] = null },
                "DENIED_BY_USER",
                ApprovalRequired: true,
                ApprovedBy: null),
            "event"
        },
        { new ApprovalRequestMessage(Guid.Parse("8d6f0c1e-7a2b-4c3d-9e8f-1a2b3c4d5e6f"), "opencode", "outlook_mail_delete", null, ["a@example.com"], "Betreff", "Erste Zeilen …"), "approval_request" },
        { new ApprovalResponseMessage(Guid.Parse("8d6f0c1e-7a2b-4c3d-9e8f-1a2b3c4d5e6f"), Approved: true, AllowForSession: false), "approval_response" },
        { new ApprovalCancelMessage(Guid.Parse("8d6f0c1e-7a2b-4c3d-9e8f-1a2b3c4d5e6f")), "approval_cancel" },
    };

    [Theory]
    [MemberData(nameof(Messages))]
    public void Serialize_WritesTypeDiscriminatorOnOneLine(IpcMessage message, string expectedType)
    {
        var line = IpcSerializer.Serialize(message);

        line.ShouldNotContain('\n');
        line.ShouldNotContain('\r');
        using var doc = JsonDocument.Parse(line);
        doc.RootElement.GetProperty("type").GetString().ShouldBe(expectedType);
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void Deserialize_RoundTrips(IpcMessage message, string expectedType)
    {
        _ = expectedType;
        var copy = IpcSerializer.Deserialize(IpcSerializer.Serialize(message));

        copy.GetType().ShouldBe(message.GetType());
        IpcSerializer.Serialize(copy).ShouldBe(IpcSerializer.Serialize(message));
    }

    [Fact]
    public void Deserialize_AcceptsTypeNotFirst()
    {
        var message = IpcSerializer.Deserialize("""{"requestId":"8d6f0c1e-7a2b-4c3d-9e8f-1a2b3c4d5e6f","type":"approval_cancel"}""");

        message.ShouldBeOfType<ApprovalCancelMessage>();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"type":"unknown"}""")]
    [InlineData("null")]
    public void Deserialize_RejectsInvalidInput(string line)
    {
        Should.Throw<IpcFormatException>(() => IpcSerializer.Deserialize(line));
    }
}
