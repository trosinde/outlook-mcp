using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OutlookMcp.Outlook;

/// <summary>
/// Finds Outlook's Object Model Guard dialog: a visible dialog of OUTLOOK.EXE whose title mentions Outlook,
/// either a classic dialog (#32770) or the newer Office dialog (NUIDialog, seen with Microsoft 365).
/// Used only while a COM call does not return (decision 0010).
/// </summary>
internal static class SecurityPromptDetector
{
    public static bool IsShowing()
    {
        var outlook = Process.GetProcessesByName("OUTLOOK");
        var ids = new HashSet<uint>(outlook.Select(p => (uint)p.Id));
        foreach (var p in outlook)
        {
            p.Dispose();
        }

        if (ids.Count == 0)
        {
            return false;
        }

        var found = false;
        NativeMethods.EnumWindows((hwnd, lParam) =>
        {
            if (!NativeMethods.IsWindowVisible(hwnd))
            {
                return true;
            }

            _ = NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (!ids.Contains(pid))
            {
                return true;
            }

            var cls = new char[64];
            var clsLength = NativeMethods.GetClassName(hwnd, cls, cls.Length);
            if (new string(cls, 0, Math.Max(0, clsLength)) is not ("#32770" or "NUIDialog"))
            {
                return true;
            }

            var title = new char[256];
            var titleLength = NativeMethods.GetWindowText(hwnd, title, title.Length);
            found = new string(title, 0, Math.Max(0, titleLength)).Contains("Outlook", StringComparison.OrdinalIgnoreCase);
            return !found;
        }, IntPtr.Zero);
        return found;
    }

    private static class NativeMethods
    {
        public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern int GetClassName(IntPtr hwnd, [Out] char[] name, int max);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern int GetWindowText(IntPtr hwnd, [Out] char[] text, int max);
    }
}
