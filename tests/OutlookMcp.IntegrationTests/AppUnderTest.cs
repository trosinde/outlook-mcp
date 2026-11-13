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

    /// <summary>Extra environment for the bridge and therefore the manager it starts.</summary>
    public Dictionary<string, string> Environment { get; } = [];

    public AppPaths Paths => AppPaths.ForCurrentUser(Instance);

    /// <summary>Writes settings.json for this instance before the manager starts.</summary>
    public void WriteSettings(string json)
    {
        System.IO.Directory.CreateDirectory(Paths.SettingsDirectory);
        File.WriteAllText(Paths.SettingsFile, json);
    }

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
        foreach (var (key, value) in Environment)
        {
            info.Environment[key] = value;
        }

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
        // A bridge that is still closing may start a manager once more; repeat until none is left.
        for (var round = 0; round < 10; round++)
        {
            var managers = RunningManagers();
            if (managers.Length == 0)
            {
                break;
            }

            foreach (var manager in managers)
            {
                using (manager)
                {
                    try
                    {
                        manager.Kill(entireProcessTree: true);
                        manager.WaitForExit(TimeSpan.FromSeconds(10));
                    }
                    catch (InvalidOperationException)
                    {
                        // already gone
                    }
                }
            }

            Thread.Sleep(300);
        }

        RemoveToastRegistration();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        TryDelete(Paths.SettingsDirectory);
        TryDelete(Paths.DataDirectory);
    }

    /// <summary>
    /// The toast library registers the exe it runs from under HKCU. Remove exactly the entries of the test exe,
    /// nothing else (decision 0014).
    /// </summary>
    private static void RemoveToastRegistration()
    {
        using var classes = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes", writable: true);
        if (classes is null)
        {
            return;
        }

        var aumid = ManagerPath.Replace('\\', '/');
        using (var aumids = classes.OpenSubKey("AppUserModelId", writable: true))
        {
            if (aumids?.GetSubKeyNames().FirstOrDefault(n => string.Equals(n, aumid, StringComparison.OrdinalIgnoreCase)) is { } key)
            {
                aumids.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
            }
        }

        using var clsids = classes.OpenSubKey("CLSID", writable: true);
        if (clsids is null)
        {
            return;
        }

        foreach (var clsid in clsids.GetSubKeyNames())
        {
            using var server = clsids.OpenSubKey(clsid + @"\LocalServer32");
            if (server?.GetValue(null) is string command && command.Contains(ManagerPath, StringComparison.OrdinalIgnoreCase))
            {
                clsids.DeleteSubKeyTree(clsid, throwOnMissingSubKey: false);
            }
        }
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
