namespace OutlookMcp.Core.Stores;

/// <summary>
/// Which adapter the manager loads (decision 0009). Only known names map to assemblies,
/// so no foreign code is ever loaded by configuration.
/// </summary>
public static class AdapterSelection
{
    public const string EnvironmentVariable = "OUTLOOKMCP_ADAPTER";
    public const string Default = "com";

    public static IReadOnlyDictionary<string, string> Assemblies { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["com"] = "OutlookMcp.Outlook.dll",
        ["fake"] = "OutlookMcp.Fake.dll",
    };

    /// <summary>Returns the adapter name to load and whether the requested one was unknown.</summary>
    public static (string Name, bool UnknownRequested) Choose(string? requested)
    {
        if (string.IsNullOrWhiteSpace(requested))
        {
            return (Default, false);
        }

        var name = requested.Trim().ToLowerInvariant();
        return Assemblies.ContainsKey(name) ? (name, false) : (Default, true);
    }
}
