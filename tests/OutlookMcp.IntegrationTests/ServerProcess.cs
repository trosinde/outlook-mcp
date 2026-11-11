using System.Reflection;

namespace OutlookMcp.IntegrationTests;

/// <summary>Locates the OutlookMcp.exe under test.</summary>
internal static class ServerProcess
{
    /// <summary>Overrides the path, e.g. to test a published build.</summary>
    public const string PathVariable = "OUTLOOKMCP_SERVER_EXE";

    public static string ExePath
    {
        get
        {
            var path = Environment.GetEnvironmentVariable(PathVariable);
            if (string.IsNullOrWhiteSpace(path))
            {
                path = typeof(ServerProcess).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .Single(a => a.Key == "ServerExe").Value;
            }

            path = Path.GetFullPath(path!);
            return File.Exists(path) ? path : throw new FileNotFoundException("OutlookMcp.exe not found. Build the solution first.", path);
        }
    }

    /// <summary>Environment for child processes: no manager autostart during tests.</summary>
    public static Dictionary<string, string?> Environment_ => new() { ["OUTLOOKMCP_NO_MANAGER_AUTOSTART"] = "1" };
}
