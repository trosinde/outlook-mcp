using System.Globalization;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using OutlookMcp.Core;

namespace OutlookMcp.IntegrationTests;

/// <summary>
/// The built executables in artifacts\app\&lt;Configuration&gt;, run as a separate test instance
/// (own pipe, mutex and data folders) so a real manager on the same machine is never touched.
/// </summary>
internal sealed class AppUnderTest : IDisposable
{
    public static string Directory { get; } =
        typeof(AppUnderTest).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "AppDirectory").Value!;

    public static string BridgePath => Path.Combine(Directory, ProductInfo.BridgeExeName);

    public static string ManagerPath => Path.Combine(Directory, ProductInfo.ManagerExeName);

    public string Instance { get; } = "it-" + Guid.NewGuid().ToString("N")[..8];

    public ProcessStartInfo StartInfo(string path, params string[] arguments)
    {
        var info = new ProcessStartInfo(path)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Directory,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment[InstanceName.EnvironmentVariable] = Instance;
        // CI has no Outlook: process tests use the fake adapter, loaded by name like the COM adapter.
        info.Environment[OutlookMcp.Core.Stores.AdapterSelection.EnvironmentVariable] = "fake";
        // The test executables are framework-dependent; point them at the runtime running the tests.
        var runtimeRoot = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));
        info.Environment["DOTNET_ROOT"] = runtimeRoot;
        info.Environment["DOTNET_ROOT_X64"] = runtimeRoot;
        return info;
    }

    /// <summary>Managers started from the test folder. Tests in this assembly run one after another.</summary>
    public static Process[] RunningManagers() =>
        [.. Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ProductInfo.ManagerExeName)).Where(IsFromTestFolder)];

    /// <summary>Manager log and process list, appended to failure messages so CI logs show the cause.</summary>
    public string Diagnostics()
    {
        var text = new System.Text.StringBuilder();
        text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"Managers from test folder: {RunningManagers().Length}");
        var logs = AppPaths.ForCurrentUser(Instance).LogDirectory;
        if (System.IO.Directory.Exists(logs))
        {
            foreach (var file in System.IO.Directory.GetFiles(logs))
            {
                using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                text.AppendLine(CultureInfo.InvariantCulture, $"--- {Path.GetFileName(file)}").AppendLine(reader.ReadToEnd());
            }
        }
        else
        {
            text.AppendLine("No manager log (manager never started or crashed before logging).");
        }

        return text.ToString();
    }

    /// <summary>
    /// Two bridges starting at once may both launch a manager; the late one sees the mutex and exits.
    /// Waits until exactly one manager is left.
    /// </summary>
    public static async Task<int> SettledManagerCountAsync(CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
        int count;
        while ((count = RunningManagers().Length) > 1 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(200, cancellationToken);
        }

        return count;
    }

    public void Dispose()
    {
        foreach (var manager in RunningManagers())
        {
            using (manager)
            {
                manager.Kill(entireProcessTree: true);
                manager.WaitForExit(TimeSpan.FromSeconds(10));
            }
        }

        var paths = AppPaths.ForCurrentUser(Instance);
        TryDelete(paths.SettingsDirectory);
        TryDelete(paths.DataDirectory);
    }

    private static bool IsFromTestFolder(Process process)
    {
        try
        {
            return string.Equals(process.MainModule?.FileName, ManagerPath, StringComparison.OrdinalIgnoreCase);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false; // another user's process
        }
    }

    private static void TryDelete(string directory)
    {
        for (var attempt = 0; attempt < 5 && System.IO.Directory.Exists(directory); attempt++)
        {
            try
            {
                System.IO.Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
                Thread.Sleep(200); // log file still closing
            }
        }
    }
}
