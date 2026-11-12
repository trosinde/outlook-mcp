using System.Globalization;
using System.IO;
using OutlookMcp.Core;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace OutlookMcp.Manager.Hosting;

/// <summary>Technical log (spec section 7): daily files, 14 kept, no mail content; level switchable at runtime.</summary>
internal static class ManagerLogging
{
    public const int RetainedFiles = 14;

    public static LoggingLevelSwitch Level { get; } = new(LogEventLevel.Information);

    public static Serilog.ILogger Create(AppPaths paths) =>
        new LoggerConfiguration()
            .MinimumLevel.ControlledBy(Level)
            // The SDK may log message payloads at debug level; payloads can hold mail content (R10).
            .MinimumLevel.Override("ModelContextProtocol", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .WriteTo.File(
                Path.Combine(paths.LogDirectory, "manager-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedFiles,
                formatProvider: CultureInfo.InvariantCulture)
            .CreateLogger();

    public static LogEventLevel Parse(string? level) => level?.Trim().ToLowerInvariant() switch
    {
        "debug" => LogEventLevel.Debug,
        "warning" => LogEventLevel.Warning,
        _ => LogEventLevel.Information,
    };
}
