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

    public static string TrayClientsFormat => Get(nameof(TrayClientsFormat));

    public static string TrayAutostart => Get(nameof(TrayAutostart));

    public static string TrayExit => Get(nameof(TrayExit));

    public static string Clients(int count) =>
        count == 1 ? TrayOneClient : string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(TrayClientsFormat), count);

    private static string Get(string name) =>
        Manager.GetString(name, CultureInfo.CurrentUICulture) ?? name;
}
