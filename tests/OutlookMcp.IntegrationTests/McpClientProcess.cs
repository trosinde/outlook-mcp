using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OutlookMcp.IntegrationTests;

/// <summary>Plays an MCP client: starts OutlookMcp.exe and speaks newline-delimited JSON-RPC over its stdio.</summary>
internal sealed class McpClientProcess : IDisposable
{
    private readonly Process _process;
    private readonly AppUnderTest _app;
    private int _nextId;

    public McpClientProcess(AppUnderTest app)
    {
        _app = app;
        _process = Process.Start(app.StartInfo(AppUnderTest.BridgePath))
            ?? throw new InvalidOperationException("Bridge did not start.");
    }

    public Process Process => _process;

    public async Task<JsonNode> RequestAsync(string method, JsonObject? parameters, CancellationToken cancellationToken)
    {
        var id = Interlocked.Increment(ref _nextId);
        var request = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method };
        if (parameters is not null)
        {
            request["params"] = parameters;
        }

        await _process.StandardInput.WriteLineAsync(request.ToJsonString().AsMemory(), cancellationToken);
        await _process.StandardInput.FlushAsync(cancellationToken);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(45)); // includes starting the manager (max. 15 s) and short approval timeouts
        while (true)
        {
            string? line;
            try
            {
                line = await _process.StandardOutput.ReadLineAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException($"No answer to '{method}' within 30 s.{_app.Diagnostics()}");
            }

            if (line is null)
            {
                var stderr = await _process.StandardError.ReadToEndAsync(cancellationToken);
                throw new InvalidOperationException($"Bridge closed stdout (exit {(_process.HasExited ? _process.ExitCode : -1)}). stderr: {stderr}{_app.Diagnostics()}");
            }

            var message = JsonNode.Parse(line)!;
            if (message["id"]?.GetValue<int>() == id)
            {
                return message;
            }
        }
    }

    public async Task<JsonNode> InitializeAsync(CancellationToken cancellationToken)
    {
        var result = await RequestAsync("initialize", new JsonObject
        {
            ["protocolVersion"] = "2025-06-18",
            ["capabilities"] = new JsonObject(),
            ["clientInfo"] = new JsonObject { ["name"] = "integration-test", ["version"] = "1.0" },
        }, cancellationToken);

        var initialized = new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" };
        await _process.StandardInput.WriteLineAsync(initialized.ToJsonString(JsonSerializerOptions.Default).AsMemory(), cancellationToken);
        await _process.StandardInput.FlushAsync(cancellationToken);
        return result;
    }

    public void CloseInput() => _process.StandardInput.Close();

    /// <summary>tools/call; returns (result node, text content parsed as JSON).</summary>
    public async Task<(JsonNode Result, JsonNode Payload)> CallToolAsync(string name, JsonObject arguments, CancellationToken cancellationToken)
    {
        var answer = await RequestAsync("tools/call", new JsonObject { ["name"] = name, ["arguments"] = arguments }, cancellationToken);
        var result = answer["result"] ?? throw new InvalidOperationException(answer.ToJsonString());
        return (result, JsonNode.Parse(result["content"]![0]!["text"]!.GetValue<string>())!);
    }

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill();
            _process.WaitForExit(TimeSpan.FromSeconds(10));
        }

        _process.Dispose();
    }
}
