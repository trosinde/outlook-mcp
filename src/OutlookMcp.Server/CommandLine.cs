namespace OutlookMcp.Server;

internal enum CommandMode
{
    Stdio,
    Version,
    Help,
    Invalid,
}

internal sealed record CommandLineOptions(CommandMode Mode);

/// <summary>Minimal argument parser. Clients start the server with <c>--stdio</c>.</summary>
internal static class CommandLine
{
    public const string Usage = """
        Outlook MCP Server

        Usage:
          OutlookMcp.exe --stdio     Run as MCP server on stdin/stdout (started by the MCP client)
          OutlookMcp.exe --version   Print the version
          OutlookMcp.exe --help      Show this help

        Configuration happens in the Outlook MCP Manager (tray icon).
        """;

    public static CommandLineOptions Parse(IReadOnlyList<string> args) => args switch
    {
        ["--stdio"] => new(CommandMode.Stdio),
        ["--version"] => new(CommandMode.Version),
        ["--help"] or ["-h"] or ["/?"] => new(CommandMode.Help),
        _ => new(CommandMode.Invalid),
    };
}
