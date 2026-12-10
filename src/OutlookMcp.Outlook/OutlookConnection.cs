using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Outlook;

/// <summary>
/// The only connection to classic Outlook (spec section 3, decision 0010). Never starts Outlook,
/// reconnects after Outlook was closed and reopened, watches every call for security prompts and hangs.
/// </summary>
internal sealed partial class OutlookConnection : IDisposable
{
    public static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    private readonly StaDispatcher _sta = new("Outlook COM");
    private readonly ILogger _logger;
    private readonly TimeProvider _time;
    private dynamic? _application;
    private dynamic? _session;

    public OutlookConnection(ILogger logger, TimeProvider time)
    {
        _logger = logger;
        _time = time;
    }

    /// <summary>Runs <paramref name="work"/> on the STA thread with the MAPI namespace.</summary>
    public async Task<T> RunAsync<T>(Func<dynamic, T> work, CancellationToken cancellationToken)
    {
        var call = _sta.InvokeAsync(() => Execute(work));
        var started = _time.GetTimestamp();
        while (true)
        {
            var finished = await Task.WhenAny(call, Task.Delay(PollInterval, _time, cancellationToken)).ConfigureAwait(false);
            if (finished == call)
            {
                return await call.ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (SecurityPromptDetector.IsShowing())
            {
                LogSecurityPrompt(_logger);
                throw new OutlookException(ErrorCodes.SecurityPrompt,
                    "Outlook is showing a security prompt. Answer it in Outlook, or install up-to-date antivirus software so Outlook trusts programmatic access.");
            }

            if (_time.GetElapsedTime(started) > CallTimeout)
            {
                throw new OutlookException(ErrorCodes.OutlookBusy,
                    $"Outlook did not answer within {CallTimeout.TotalSeconds:0} s. A dialog may be open in Outlook.");
            }
        }
    }

    private T Execute<T>(Func<dynamic, T> work)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return work(Session());
            }
            catch (COMException ex) when (IsDisconnected(ex))
            {
                Reset();
                if (attempt >= 2)
                {
                    throw new OutlookException(ErrorCodes.OutlookNotRunning, "The connection to Outlook was lost. Start Outlook and try again.", ex);
                }

                LogReconnect(_logger, ex.HResult);
            }
            catch (COMException ex) when (IsBusy(ex))
            {
                throw new OutlookException(ErrorCodes.OutlookBusy, "Outlook is busy. Close open dialogs in Outlook and try again.", ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                // Object Model Guard: the security prompt was denied, or Outlook refused without asking.
                throw new OutlookException(ErrorCodes.SecurityPrompt,
                    "Outlook refused programmatic access (security prompt denied or antivirus not recognised by Outlook).", ex);
            }
        }
    }

    private dynamic Session()
    {
        if (_session is not null)
        {
            return _session;
        }

        if (!IsRunning("OUTLOOK"))
        {
            if (IsRunning("olk"))
            {
                throw new OutlookException(ErrorCodes.NewOutlookUnsupported,
                    "Only the new Outlook is running. It has no programming interface; switch back to classic Outlook.");
            }

            throw new OutlookException(ErrorCodes.OutlookNotRunning, "Classic Outlook is not running. Start Outlook and try again.");
        }

        var type = Type.GetTypeFromProgID("Outlook.Application")
            ?? throw new OutlookException(ErrorCodes.NewOutlookUnsupported, "Classic Outlook is not installed.");

        try
        {
            // Outlook is a single-instance COM server: this attaches to the running process (spec section 3).
            _application = Activator.CreateInstance(type)
                ?? throw new OutlookException(ErrorCodes.OutlookNotRunning, "Outlook could not be reached.");
            _session = _application.GetNamespace("MAPI");
            LogConnected(_logger);
            return _session;
        }
        catch (COMException ex)
        {
            Reset();
            throw new OutlookException(ErrorCodes.OutlookNotRunning,
                "Outlook could not be reached. Outlook and this program must run with the same rights (not one of them as administrator).", ex);
        }
    }

    private void Reset()
    {
        Release(ref _session);
        Release(ref _application);
    }

    private static void Release(ref dynamic? com)
    {
        if (com is not null && Marshal.IsComObject(com))
        {
            Marshal.FinalReleaseComObject(com);
        }

        com = null;
    }

    internal static bool IsRunning(string processName)
    {
        var processes = Process.GetProcessesByName(processName);
        foreach (var p in processes)
        {
            p.Dispose();
        }

        return processes.Length > 0;
    }

    /// <summary>Read-only registry check of the Outlook class (HKCR); starts nothing.</summary>
    internal static bool IsInstalled() => Type.GetTypeFromProgID("Outlook.Application") is not null;

    internal static bool IsDisconnected(COMException ex) => unchecked((uint)ex.HResult) is
        0x80010108 // RPC_E_DISCONNECTED
        or 0x800706BA // RPC_S_SERVER_UNAVAILABLE
        or 0x800706BE // RPC_S_CALL_FAILED
        or 0x800401FD // CO_E_OBJNOTCONNECTED
        or 0x80080005; // CO_E_SERVER_EXEC_FAILURE

    internal static bool IsBusy(COMException ex) => unchecked((uint)ex.HResult) is
        0x80010001 // RPC_E_CALL_REJECTED
        or 0x8001010A; // RPC_E_SERVERCALL_RETRYLATER

    public void Dispose()
    {
        try
        {
            _sta.InvokeAsync(() =>
            {
                Reset();
                return true;
            }).Wait(TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
            // Outlook is gone; nothing to release.
        }

        _sta.Dispose();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Connected to classic Outlook")]
    private static partial void LogConnected(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Outlook connection lost (0x{HResult:X8}); reconnecting")]
    private static partial void LogReconnect(ILogger logger, int hResult);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outlook security prompt detected")]
    private static partial void LogSecurityPrompt(ILogger logger);
}

/// <summary>Releases the COM objects of one call in reverse order (spec section 3: release consistently).</summary>
internal sealed class ComScope : IDisposable
{
    private readonly Stack<object> _objects = new();

    public dynamic Track(object? com)
    {
        if (com is not null && Marshal.IsComObject(com))
        {
            _objects.Push(com);
        }

        return com!;
    }

    public void Dispose()
    {
        while (_objects.TryPop(out var com))
        {
            Marshal.ReleaseComObject(com);
        }
    }
}
