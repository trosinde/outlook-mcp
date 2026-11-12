using System.Security.Principal;
using OutlookMcp.Core;
using OutlookMcp.Core.Bridge;
using OutlookMcp.Stdio;

// OutlookMcp.exe: relays stdio 1:1 to the manager's named pipe. Nothing else lives here (spec section 3).
// stdout belongs to the MCP protocol; messages for humans go to stderr only.
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

try
{
    var sid = WindowsIdentity.GetCurrent().User?.Value
        ?? throw new ManagerUnavailableException("The current Windows user has no SID.");
    var pipeName = UserScope.PipeName(sid, InstanceName.FromEnvironment());
    var managerPath = Path.Combine(AppContext.BaseDirectory, ProductInfo.ManagerExeName);

    var connector = new ManagerConnector(new NamedPipeConnector(pipeName), new ManagerProcessStarter(managerPath), TimeProvider.System);
    var manager = await connector.ConnectAsync(stop.Token);
    await using (manager)
    {
        await using var stdin = Console.OpenStandardInput();
        await using var stdout = Console.OpenStandardOutput();
        await StreamRelay.RunAsync(stdin, stdout, manager, stop.Token);
    }

    return 0;
}
catch (ManagerUnavailableException ex)
{
    await Console.Error.WriteLineAsync($"{ProductInfo.DisplayName}: {ex.Message}");
    return 2;
}
catch (ArgumentException ex)
{
    await Console.Error.WriteLineAsync($"{ProductInfo.DisplayName}: {ex.Message}");
    return 2;
}
catch (OperationCanceledException)
{
    return 0;
}
catch (IOException)
{
    // Client or manager went away mid-stream; nothing left to relay.
    return 0;
}
