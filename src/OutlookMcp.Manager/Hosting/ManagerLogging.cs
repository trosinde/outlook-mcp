using System.Globalization;
using System.IO;
using OutlookMcp.Core;
using Serilog;
using Serilog.Events;

namespace OutlookMcp.Manager.Hosting;

/// <summary>Technical log (spec section 7): daily files, 14 kept, no mail content.</summary>
internal static class ManagerLogging
{
    public const int RetainedFiles = 14;

    public static Serilog.ILogger Create(AppPaths paths) =>
        new LoggerConfiguration()
            .MinimumLevel.Information()
            // The SDK may log message payloads at debug level; payloads can hold mail content (R10).
            .MinimumLevel.Override("ModelContextProtocol", LogEventLevel.Warning)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .WriteTo.File(
                Path.Combine(paths.LogDirectory, "manager-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedFiles,
                formatProvider: CultureInfo.InvariantCulture)
            .CreateLogger();
}
