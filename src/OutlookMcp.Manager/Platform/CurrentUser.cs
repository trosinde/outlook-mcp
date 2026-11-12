using System.Security.Principal;

namespace OutlookMcp.Manager.Platform;

internal static class CurrentUser
{
    public static string Sid() =>
        WindowsIdentity.GetCurrent().User?.Value
        ?? throw new InvalidOperationException("The current Windows user has no SID.");
}
