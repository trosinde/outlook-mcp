using System.IO.Pipes;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Core.Policy;
using OutlookMcp.Core.Stores;
using OutlookMcp.Core.Tools;
using OutlookMcp.Fake;

namespace OutlookMcp.Tests;

/// <summary>Real MCP client and server over in-memory pipes, with the fake adapter behind the tools.</summary>
internal sealed class ToolHarness : IAsyncDisposable
{
    public const string ClientName = "Test Client";

    public static readonly DateTimeOffset Now = new(2026, 11, 12, 8, 0, 0, TimeSpan.Zero);

    /// <summary>Fixed UTC+1 without daylight saving, so expected times are easy to read.</summary>
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("Test/Plus1", TimeSpan.FromHours(1), "Test", "Test");

    private readonly AnonymousPipeServerStream _clientToServer = new(PipeDirection.Out);
    private readonly AnonymousPipeServerStream _serverToClient = new(PipeDirection.Out);
    private readonly AnonymousPipeClientStream _serverInput;
    private readonly AnonymousPipeClientStream _clientInput;
    private readonly CancellationTokenSource _stop = new();
    private Task? _server;

    public ToolHarness(FakeWorld? world = null, AdapterCapabilities? capabilities = null)
    {
        var time = new ManualTime();
        time.Advance(Now - time.GetUtcNow());
        Time = time;
        World = world ?? FakeWorld.CreateDemo(time);
        Adapter = new FakeOutlookAdapter(World);
        IOutlookAdapter adapter = capabilities is { } c ? new LimitedAdapter(Adapter, c) : Adapter;
        Environment = new ToolEnvironment(adapter, Zone, time, new SettingsAccountVisibility(() => Settings), () => Settings.AllowedAttachmentFolders);
        Policy = new PolicyEngine(() => Settings);
        Gate = new ToolGate(Environment, Policy, Approvals, Audit, () => Settings);
        Tools = ToolCatalog.Create(Environment, Gate);
        ToolCatalog.Publish(Registry, Tools, Policy);
        _serverInput = new AnonymousPipeClientStream(PipeDirection.In, _clientToServer.ClientSafePipeHandle);
        _clientInput = new AnonymousPipeClientStream(PipeDirection.In, _serverToClient.ClientSafePipeHandle);
    }

    public FakeWorld World { get; }

    public ManualTime Time { get; }

    /// <summary>Settings the policy reads; change them and call <see cref="Republish"/>.</summary>
    public AppSettings Settings { get; set; } = new();

    public FakeApprovals Approvals { get; } = new();

    public MemoryAudit Audit { get; } = new();

    public PolicyEngine Policy { get; }

    public ToolGate Gate { get; }

    public IReadOnlyList<ModelContextProtocol.Server.McpServerTool> Tools { get; }

    public void Republish() => ToolCatalog.Publish(Registry, Tools, Policy);

    public FakeOutlookAdapter Adapter { get; }

    public ToolEnvironment Environment { get; }

    public ToolRegistry Registry { get; } = new();

    /// <summary>The server side; lists the connected clients.</summary>
    public McpSession Session => _session ??= new McpSession(Registry);

    private McpSession? _session;

    public McpClient? Client { get; private set; }

    public async Task<McpClient> ConnectAsync()
    {
        _server = Session.RunAsync(_serverInput, _serverToClient, _stop.Token);
        Client = await McpClient.CreateAsync(
            new StreamClientTransport(_clientToServer, _clientInput),
            new McpClientOptions { ClientInfo = new Implementation { Name = ClientName, Version = "1.0" } },
            cancellationToken: TestContext.Current.CancellationToken);
        return Client;
    }

    /// <summary>Calls a tool and returns the parsed JSON plus whether it was an error.</summary>
    public async Task<(JsonElement Json, bool IsError)> CallAsync(string tool, Dictionary<string, object?>? arguments = null)
    {
        var client = Client ?? await ConnectAsync();
        var result = await client.CallToolAsync(tool, arguments, cancellationToken: TestContext.Current.CancellationToken);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        return (JsonDocument.Parse(text).RootElement.Clone(), result.IsError == true);
    }

    public async Task<JsonElement> OkAsync(string tool, Dictionary<string, object?>? arguments = null)
    {
        var (json, isError) = await CallAsync(tool, arguments);
        Assert.False(isError, json.ToString());
        return json;
    }

    public async Task<string> ErrorCodeAsync(string tool, Dictionary<string, object?>? arguments = null)
    {
        var (json, isError) = await CallAsync(tool, arguments);
        Assert.True(isError, json.ToString());
        return json.GetProperty("error").GetProperty("code").GetString()!;
    }

    public async ValueTask DisposeAsync()
    {
        if (Client is not null)
        {
            await Client.DisposeAsync();
        }

        await _stop.CancelAsync();
        await _clientToServer.DisposeAsync();
        await _serverToClient.DisposeAsync();
        if (_server is not null)
        {
            try
            {
                await _server;
            }
            catch (OperationCanceledException)
            {
            }
            catch (IOException)
            {
            }
        }

        await _serverInput.DisposeAsync();
        await _clientInput.DisposeAsync();
        _stop.Dispose();
    }

    /// <summary>Same stores, fewer capabilities: shows that tools follow the adapter's capabilities.</summary>
    private sealed class LimitedAdapter(IOutlookAdapter inner, AdapterCapabilities capabilities) : IOutlookAdapter
    {
        public string Name => inner.Name;

        public AdapterCapabilities Capabilities => capabilities;

        public IMailStore Mail => inner.Mail;

        public ICategoryStore Categories => inner.Categories;

        public ICalendarStore Calendar => inner.Calendar;

        public IMailWriter MailWriter => inner.MailWriter;

        public ICalendarWriter CalendarWriter => inner.CalendarWriter;

        public Task<AdapterStatus> GetStatusAsync(CancellationToken cancellationToken) => inner.GetStatusAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}

/// <summary>Answers approvals as the test says and records what was asked.</summary>
internal sealed class FakeApprovals : IApprovalService
{
    public ApprovalAnswer Answer { get; set; } = ApprovalAnswer.Approved;

    public List<ApprovalRequest> Requests { get; } = [];

    public Task<ApprovalAnswer> RequestAsync(ApprovalRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.FromResult(Answer);
    }
}

internal sealed class MemoryAudit : IAuditLog
{
    public List<AuditEntry> Entries { get; } = [];

    public bool Fail { get; set; }

    public Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        if (Fail)
        {
            throw new IOException("audit broken");
        }

        Entries.Add(entry);
        return Task.CompletedTask;
    }
}
