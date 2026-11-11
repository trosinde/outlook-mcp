using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using OutlookMcp.Core.Mcp;
using Shouldly;

namespace OutlookMcp.Tests.Mcp;

public class ClientSessionTests
{
    [Fact]
    public void Observe_Initialize_IdentifiesClient()
    {
        var session = new ClientSession();
        Implementation? identified = null;
        session.Identified += (_, client) => identified = client;

        session.Observe(Initialize("""{"clientInfo":{"name":"opencode","version":"1.4"}}"""));

        identified.ShouldNotBeNull().Name.ShouldBe("opencode");
        identified.Version.ShouldBe("1.4");
        session.Client.ShouldBeSameAs(identified);
    }

    [Fact]
    public void Observe_PerRequestMeta_IdentifiesClient()
    {
        var session = new ClientSession();
        var message = new JsonRpcRequest
        {
            Method = "tools/list",
            Context = new JsonRpcMessageContext { ClientInfo = new Implementation { Name = "claude-code", Version = "2.1.322" } },
        };

        session.Observe(message);

        session.Client.ShouldNotBeNull().Name.ShouldBe("claude-code");
    }

    [Fact]
    public void Observe_RaisesIdentifiedOnlyOnce()
    {
        var session = new ClientSession();
        var count = 0;
        session.Identified += (_, _) => count++;

        session.Observe(Initialize("""{"clientInfo":{"name":"a","version":"1"}}"""));
        session.Observe(Initialize("""{"clientInfo":{"name":"b","version":"1"}}"""));

        count.ShouldBe(1);
        session.Client!.Name.ShouldBe("a");
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"clientInfo":{}}""")]
    [InlineData("""{"clientInfo":{"name":""}}""")]
    [InlineData("""{"clientInfo":{"name":42}}""")]
    [InlineData("""{"clientInfo":"x"}""")]
    public void Observe_InitializeWithoutUsableName_IsIgnored(string parameters)
    {
        var session = new ClientSession();

        session.Observe(Initialize(parameters));

        session.Client.ShouldBeNull();
    }

    [Fact]
    public void Observe_InitializeWithoutVersion_UsesEmptyVersion()
    {
        var session = new ClientSession();

        session.Observe(Initialize("""{"clientInfo":{"name":"x"}}"""));

        session.Client!.Version.ShouldBe(string.Empty);
    }

    [Fact]
    public void Observe_OtherMessages_AreIgnored()
    {
        var session = new ClientSession();

        session.Observe(new JsonRpcNotification { Method = "notifications/initialized" });
        session.Observe(new JsonRpcRequest { Method = "ping" });

        session.Client.ShouldBeNull();
    }

    private static JsonRpcRequest Initialize(string parameters) =>
        new() { Method = "initialize", Params = JsonNode.Parse(parameters) };
}
