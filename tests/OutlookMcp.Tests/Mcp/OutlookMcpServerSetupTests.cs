using ModelContextProtocol.Server;
using OutlookMcp.Core.Mcp;
using Shouldly;

namespace OutlookMcp.Tests.Mcp;

public class OutlookMcpServerSetupTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Configure_RejectsEmptyVersion(string version)
    {
        Should.Throw<ArgumentException>(() => OutlookMcpServerSetup.Configure(new McpServerOptions(), version));
    }

    [Fact]
    public void Configure_KeepsExistingToolCollection()
    {
        var options = new McpServerOptions { ToolCollection = [] };
        var tools = options.ToolCollection;

        OutlookMcpServerSetup.Configure(options, "1.0.0");

        options.ToolCollection.ShouldBeSameAs(tools);
    }
}
