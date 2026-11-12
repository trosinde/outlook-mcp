using System.Globalization;
using System.Resources;
using System.Text;

namespace OutlookMcp.Manager.Resources;

/// <summary>All user-visible texts (spec section 6: DE and EN from resources). German is the neutral language.</summary>
internal static class Strings
{
    private static readonly ResourceManager Manager = new("OutlookMcp.Manager.Resources.Strings", typeof(Strings).Assembly);

    public static string TrayStatusReady => Get(nameof(TrayStatusReady));

    public static string TrayOneClient => Get(nameof(TrayOneClient));

    public static string TrayAutostart => Get(nameof(TrayAutostart));

    public static string TrayExit => Get(nameof(TrayExit));

    public static string TrayReadOnly => Get(nameof(TrayReadOnly));

    public static string TraySettingsBroken => Get(nameof(TraySettingsBroken));

    public static string ApprovalTitle => Get(nameof(ApprovalTitle));

    public static string ApprovalTool => Get(nameof(ApprovalTool));

    public static string ApprovalFrom => Get(nameof(ApprovalFrom));

    public static string ApprovalTo => Get(nameof(ApprovalTo));

    public static string ApprovalCc => Get(nameof(ApprovalCc));

    public static string ApprovalSubject => Get(nameof(ApprovalSubject));

    public static string ApprovalSession => Get(nameof(ApprovalSession));

    public static string ApprovalApprove => Get(nameof(ApprovalApprove));

    public static string ApprovalDeny => Get(nameof(ApprovalDeny));

    public static string Clients(int count) => count == 1 ? TrayOneClient : Format("TrayClientsFormat", count);

    public static string Pending(int count) => Format("TrayPendingFormat", count);

    public static string StatusPending(int count) => Format("TrayStatusPendingFormat", count);

    public static string ExpiresIn(TimeSpan left) => Format("ApprovalExpiresFormat", left.ToString(@"mm\:ss", CultureInfo.InvariantCulture));

    /// <summary>"Claude Code möchte eine Mail senden".</summary>
    public static string Headline(string? client, string tool) =>
        Format("ApprovalHeadlineFormat", string.IsNullOrWhiteSpace(client) || client == "unknown" ? Get("ApprovalUnknownClient") : client,
            Manager.GetString("Action_" + tool, CultureInfo.CurrentUICulture) ?? tool);

    private static string Format(string name, params object[] values) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Get(name)), values);

    private static string Get(string name) => Manager.GetString(name, CultureInfo.CurrentUICulture) ?? name;
}
