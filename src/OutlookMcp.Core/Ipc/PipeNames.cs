using System.Text.RegularExpressions;

namespace OutlookMcp.Core.Ipc;

/// <summary>Names of the per-user named pipe between MCP server processes and the manager.</summary>
public static partial class PipeNames
{
    /// <summary>Prefix of the pipe name. The full name is <c>OutlookMcp-&lt;User-SID&gt;</c>.</summary>
    public const string Prefix = "OutlookMcp-";

    /// <summary>Returns the pipe name for the user with the given security identifier.</summary>
    /// <exception cref="ArgumentException">The value is not a valid SID string (e.g. <c>S-1-5-21-…</c>).</exception>
    public static string ForUser(string userSid)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userSid);
        if (!SidPattern().IsMatch(userSid))
        {
            throw new ArgumentException($"'{userSid}' is not a valid SID.", nameof(userSid));
        }

        return Prefix + userSid;
    }

    [GeneratedRegex(@"^S-1-\d+(-\d+)+$", RegexOptions.CultureInvariant)]
    private static partial Regex SidPattern();
}
