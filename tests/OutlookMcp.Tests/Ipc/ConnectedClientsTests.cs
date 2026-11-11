using Microsoft.Extensions.Time.Testing;
using OutlookMcp.Core.Ipc;
using Shouldly;

namespace OutlookMcp.Tests.Ipc;

public class ConnectedClientsTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 11, 14, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Register_AddsClientAndRaisesChanged()
    {
        var clients = new ConnectedClients(_time);
        var raised = 0;
        clients.Changed += (_, _) => raised++;
        var id = Guid.NewGuid();

        var client = clients.Register(id, new HelloMessage("claude-code", "2.1", 42, "2.0.0"));

        raised.ShouldBe(1);
        client.ShouldBe(new ConnectedClient(id, "claude-code", "2.1", 42, "2.0.0", _time.GetUtcNow()));
        clients.Current.ShouldBe([client]);
    }

    [Fact]
    public void Current_IsOrderedByConnectionTime()
    {
        var clients = new ConnectedClients(_time);
        clients.Register(Guid.NewGuid(), new HelloMessage("b", null, 2, "2.0.0"));
        _time.Advance(TimeSpan.FromSeconds(1));
        clients.Register(Guid.NewGuid(), new HelloMessage("a", null, 1, "2.0.0"));

        clients.Current.Select(c => c.ClientName).ShouldBe(["b", "a"]);
    }

    [Fact]
    public void Register_SameConnectionTwice_Replaces()
    {
        var clients = new ConnectedClients(_time);
        var id = Guid.NewGuid();
        clients.Register(id, new HelloMessage("unknown", null, 1, "2.0.0"));
        clients.Register(id, new HelloMessage("opencode", null, 1, "2.0.0"));

        clients.Current.Single().ClientName.ShouldBe("opencode");
    }

    [Fact]
    public void Remove_UnknownId_DoesNotRaise()
    {
        var clients = new ConnectedClients(_time);
        var raised = 0;
        clients.Changed += (_, _) => raised++;

        clients.Remove(Guid.NewGuid());

        raised.ShouldBe(0);
    }

    [Fact]
    public void Remove_KnownId_RemovesAndRaises()
    {
        var clients = new ConnectedClients(_time);
        var id = Guid.NewGuid();
        clients.Register(id, new HelloMessage("x", null, 1, "2.0.0"));
        var raised = 0;
        clients.Changed += (_, _) => raised++;

        clients.Remove(id);

        raised.ShouldBe(1);
        clients.Current.ShouldBeEmpty();
    }

    [Fact]
    public void Register_NullHello_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new ConnectedClients().Register(Guid.NewGuid(), null!));
    }
}
