using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace OutlookMcp.Server;

/// <summary>Starts the tray app if it is not running.</summary>
internal interface IManagerLauncher
{
    /// <summary>Tries to start <c>OutlookMcpManager.exe</c> from the server's folder. Returns false if not possible.</summary>
    bool TryStart();
}

internal sealed partial class ManagerLauncher(ILogger<ManagerLauncher> logger) : IManagerLauncher
{
    /// <summary>Set to <c>1</c> to suppress the autostart (tests, CI).</summary>
    public const string DisableVariable = "OUTLOOKMCP_NO_MANAGER_AUTOSTART";

    public const string ManagerExeName = "OutlookMcpManager.exe";

    public bool TryStart()
    {
        if (Environment.GetEnvironmentVariable(DisableVariable) == "1")
        {
            return false;
        }

        // The actual folder of this EXE (ZIP variant: wherever it was unpacked, spec section 8).
        var path = Path.Combine(AppContext.BaseDirectory, ManagerExeName);
        if (!File.Exists(path))
        {
            LogManagerMissing(path);
            return false;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = AppContext.BaseDirectory });
            LogManagerStarted(path);
            return process is not null;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            LogManagerStartFailed(ex, path);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Manager not found at {Path}")]
    private partial void LogManagerMissing(string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Manager started from {Path}")]
    private partial void LogManagerStarted(string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Manager could not be started from {Path}")]
    private partial void LogManagerStartFailed(Exception ex, string path);
}
