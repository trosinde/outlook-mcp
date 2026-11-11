using Serilog;
using Serilog.Events;

namespace OutlookMcp.Server;

internal static class ServerLogging
{
    /// <summary>
    /// File log only (never stdout). Several server processes write to the same daily file,
    /// therefore <c>shared: true</c>. 14 files are kept (spec section 7).
    /// </summary>
    public static Serilog.ILogger Create(string logDirectory) => new LoggerConfiguration()
        .MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
        .MinimumLevel.Override("ModelContextProtocol", LogEventLevel.Warning)
        .Enrich.WithProperty("Pid", Environment.ProcessId)
        .WriteTo.File(
            Path.Combine(logDirectory, "server-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14,
            shared: true,
            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] ({Pid}) {Message:lj}{NewLine}{Exception}",
            formatProvider: System.Globalization.CultureInfo.InvariantCulture)
        .CreateLogger();
}
