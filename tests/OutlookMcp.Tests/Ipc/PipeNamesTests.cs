using OutlookMcp.Core.Ipc;
using Shouldly;

namespace OutlookMcp.Tests.Ipc;

public class PipeNamesTests
{
    [Fact]
    public void ForUser_PrefixesSid()
    {
        PipeNames.ForUser("S-1-5-21-1004336348-1177238915-682003330-512")
            .ShouldBe("OutlookMcp-S-1-5-21-1004336348-1177238915-682003330-512");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("S-1")]
    [InlineData("S-1-5-21-abc")]
    [InlineData("..\\pipe\\other")]
    public void ForUser_RejectsInvalidSid(string sid)
    {
        Should.Throw<ArgumentException>(() => PipeNames.ForUser(sid));
    }
}
