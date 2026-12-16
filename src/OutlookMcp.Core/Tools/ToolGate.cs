using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OutlookMcp.Core.Audit;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Policy;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Tools;

/// <summary>
/// The one gate every tool call passes (permissions spec): policy → approval → execution → audit.
/// A denied or expired approval never reaches the store.
/// </summary>
public sealed partial class ToolGate(
    ToolEnvironment env,
    PolicyEngine policy,
    IApprovalService approvals,
    IAuditLog audit,
    Func<AppSettings> settings,
    ILogger? logger = null)
{
    private const int TextStartLength = 300;
    private readonly ILogger _logger = logger ?? NullLogger.Instance;

    public PolicyEngine Policy => policy;

    public async ValueTask<CallToolResult> RunAsync(
        string tool, IDictionary<string, JsonElement>? arguments, string client, Func<CancellationToken, ValueTask<CallToolResult>> execute, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(execute);
        var started = Stopwatch.GetTimestamp();
        var args = new ToolArguments(arguments);
        CallToolResult result;
        ApprovalSource source;

        try
        {
            (result, source) = await DecideAndRunAsync(tool, args, client, execute, cancellationToken).ConfigureAwait(false);
        }
        catch (OutlookException ex)
        {
            (result, source) = (ToolResults.Error(ex.Code, ex.Message), ApprovalSource.Policy);
        }

        var parameters = args.ForAudit();
        if (tool == ToolInfos.SaveAttachments && result.IsError != true)
        {
            parameters = WithSavedFiles(parameters, result);
        }

        var entry = new AuditEntry(
            env.Time.GetUtcNow(), client, tool, parameters, ResultCode(result), source,
            (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        try
        {
            await audit.WriteAsync(entry, CancellationToken.None).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A broken audit database must not fail the call that already ran.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogAuditFailed(_logger, ex, tool);
        }

        return result;
    }

    private async Task<(CallToolResult, ApprovalSource)> DecideAndRunAsync(
        string tool, ToolArguments args, string client, Func<CancellationToken, ValueTask<CallToolResult>> execute, CancellationToken cancellationToken)
    {
        var othersAffected = tool == ToolInfos.CalendarUpdate && await UpdateAffectsOthersAsync(args, cancellationToken).ConfigureAwait(false);
        var decision = policy.Decide(tool, othersAffected);
        ApprovalSource source;
        switch (decision)
        {
            case PolicyDecision.Blocked:
                return (ToolResults.Error(ErrorCodes.DeniedByPolicy, $"{tool} is blocked in the settings."), ApprovalSource.DeniedByPolicy);
            case PolicyDecision.AllowedBySession:
                source = ApprovalSource.Session;
                break;
            case PolicyDecision.Ask:
                var timeout = settings().ApprovalTimeout;
                var request = await DescribeAsync(tool, args, client, env.Time.GetUtcNow() + timeout, cancellationToken).ConfigureAwait(false);
                var answer = await approvals.RequestAsync(request, cancellationToken).ConfigureAwait(false);
                switch (answer)
                {
                    case ApprovalAnswer.Denied:
                        return (ToolResults.Error(ErrorCodes.DeniedByUser, "The user rejected this action. Nothing was done."), ApprovalSource.DeniedByUser);
                    case ApprovalAnswer.TimedOut:
                        return (ToolResults.Error(ErrorCodes.DeniedByUser, $"No approval within {timeout.TotalSeconds:0} s. Nothing was done."), ApprovalSource.TimedOut);
                    case ApprovalAnswer.ApprovedForSession:
                        policy.AllowForSession(tool);
                        break;
                }

                source = ApprovalSource.User;
                break;
            default:
                source = ApprovalSource.Policy;
                break;
        }

        return (await execute(cancellationToken).ConfigureAwait(false), source);
    }

    private async Task<bool> UpdateAffectsOthersAsync(ToolArguments args, CancellationToken cancellationToken)
    {
        if (args.String("id") is not { Length: > 0 } id)
        {
            return false;
        }

        try
        {
            return (await env.Adapter.Calendar.GetAsync(id, cancellationToken).ConfigureAwait(false)).OthersAffected;
        }
        catch (OutlookException ex) when (ex.Code == ErrorCodes.NotFound)
        {
            return false; // the tool itself reports NOT_FOUND
        }
    }

    /// <summary>Details for the dialog (spec section 5). Unknown items fail here with NOT_FOUND instead of asking.</summary>
    private async Task<ApprovalRequest> DescribeAsync(string tool, ToolArguments args, string client, DateTimeOffset expires, CancellationToken cancellationToken)
    {
        string? account = null;
        IReadOnlyList<string> to = args.Strings("to", "attendees");
        IReadOnlyList<string> cc = [.. args.Strings("cc", "optional_attendees"), .. args.Strings("bcc").Select(b => b + " (Bcc)")];
        var subject = args.String("subject");
        var text = args.String("body") ?? args.String("message");

        if (args.String("id") is { Length: > 0 } id)
        {
            if (tool.StartsWith("outlook_mail_", StringComparison.Ordinal))
            {
                var mail = await env.Adapter.Mail.GetAsync(id, cancellationToken).ConfigureAwait(false);
                await env.EnsureVisibleAsync(mail.Summary.AccountId, calendar: false, cancellationToken).ConfigureAwait(false);
                account = await AccountNameAsync(mail.Summary.AccountId, cancellationToken).ConfigureAwait(false);
                subject ??= mail.Summary.Subject;
                if (to.Count == 0 && mail.Summary.From?.Address is { } from)
                {
                    to = [from];
                    if (args.Bool("reply_all"))
                    {
                        cc = [.. mail.To.Concat(mail.Cc).Select(a => a.Address).OfType<string>()];
                    }
                }
            }
            else
            {
                var item = await env.Adapter.Calendar.GetAsync(id, cancellationToken).ConfigureAwait(false);
                await env.EnsureVisibleAsync(item.Summary.AccountId, calendar: true, cancellationToken).ConfigureAwait(false);
                account = await AccountNameAsync(item.Summary.AccountId, cancellationToken).ConfigureAwait(false);
                subject ??= item.Summary.Subject;
                if (to.Count == 0)
                {
                    to = [.. item.Attendees.Where(a => a.Type != AttendeeType.Optional).Select(a => a.Address ?? a.Name).OfType<string>()];
                    cc = [.. item.Attendees.Where(a => a.Type == AttendeeType.Optional).Select(a => a.Address ?? a.Name).OfType<string>()];
                }
            }
        }
        else
        {
            var calendar = tool.StartsWith("outlook_calendar_", StringComparison.Ordinal);
            account = (await env.ResolveAccountAsync(args.String("account"), calendar, cancellationToken).ConfigureAwait(false)).DisplayName;
        }

        if (tool == ToolInfos.SaveAttachments)
        {
            // Nobody receives anything: the dialog names the folder and the files instead of recipients.
            to = [];
            cc = [];
            var names = args.Strings("names");
            text = $"Save {(names.Count == 0 ? "all attachments" : string.Join(", ", names))} to {args.String("target_folder")}";
        }

        var start = text is { Length: > TextStartLength } ? text[..TextStartLength] + " …" : text;
        return new ApprovalRequest(Guid.NewGuid(), tool, client, account, to, cc, subject, start, expires, text);
    }

    private async Task<string?> AccountNameAsync(string accountId, CancellationToken cancellationToken) =>
        (await env.Adapter.Mail.ListAccountsAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(a => a.Id == accountId)?.DisplayName;

    private static string ResultCode(CallToolResult result)
    {
        if (result.IsError != true)
        {
            return "ok";
        }

        try
        {
            var text = result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text;
            return text is null ? "error" : JsonDocument.Parse(text).RootElement.GetProperty("error").GetProperty("code").GetString() ?? "error";
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return "error";
        }
    }

    /// <summary>
    /// Audit of outlook_mail_save_attachments: per attachment its file name, size, path and whether text was extracted.
    /// Never the text itself (audit-logging spec).
    /// </summary>
    internal static string WithSavedFiles(string parameters, CallToolResult result)
    {
        try
        {
            var text = result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text;
            if (text is null || System.Text.Json.Nodes.JsonNode.Parse(parameters) is not System.Text.Json.Nodes.JsonObject audit)
            {
                return parameters;
            }

            using var answer = JsonDocument.Parse(text);
            var saved = new System.Text.Json.Nodes.JsonArray();
            foreach (var file in answer.RootElement.GetProperty("attachments").EnumerateArray())
            {
                saved.Add(new System.Text.Json.Nodes.JsonObject
                {
                    ["name"] = file.GetProperty("name").GetString(),
                    ["size"] = file.TryGetProperty("size", out var size) ? size.GetInt64() : 0,
                    ["path"] = file.TryGetProperty("path", out var path) ? path.GetString() : null,
                    ["text_extracted"] = file.TryGetProperty("text", out var content) && content.ValueKind == JsonValueKind.String,
                    ["skipped_reason"] = file.TryGetProperty("skipped_reason", out var reason) ? reason.GetString() : null,
                });
            }

            audit["saved"] = saved;
            return audit.ToJsonString();
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return parameters;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Audit entry for {Tool} could not be written")]
    private static partial void LogAuditFailed(ILogger logger, Exception exception, string tool);
}

/// <summary>Wraps a tool so that its calls run through the <see cref="ToolGate"/>.</summary>
public sealed class GatedTool(McpServerTool inner, ToolGate gate) : DelegatingMcpServerTool(inner)
{
    public override ValueTask<CallToolResult> InvokeAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var client = request.Server.ClientInfo?.Name ?? "unknown";
        return gate.RunAsync(ProtocolTool.Name, request.Params?.Arguments, client, ct => base.InvokeAsync(request, ct), cancellationToken);
    }
}
