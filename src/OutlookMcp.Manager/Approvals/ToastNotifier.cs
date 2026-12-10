using Microsoft.Extensions.Logging;
using Microsoft.Toolkit.Uwp.Notifications;
using OutlookMcp.Core.Tools;
using OutlookMcp.Core.Vacation;
using OutlookMcp.Manager.Resources;

namespace OutlookMcp.Manager.Approvals;

/// <summary>
/// Windows toast with "Approve"/"Reject" (UI template screen 8, decision 0014). A second way to answer:
/// if Windows suppresses toasts (Do not disturb), the dialog still decides.
/// </summary>
internal sealed partial class ToastNotifier : IDisposable
{
    private const string Group = "approvals";
    private readonly ILogger<ToastNotifier> _logger;
    private readonly Lock _gate = new();
    private bool _subscribed;

    public ToastNotifier(ILogger<ToastNotifier> logger) => _logger = logger;

    /// <summary>Raised on a background thread: request id and whether the user approved.</summary>
    public event EventHandler<ToastAnswer>? Answered;

    /// <summary>Raised when the toast body (not a button) is clicked.</summary>
    public event EventHandler? Opened;

    /// <summary>Raised when "Edit text" of a vacation toast is clicked: the pop-up comes to the front.</summary>
    public event EventHandler<Guid>? EditRequested;

    /// <summary>Vacation helper (artboard 12): Decline, Edit text, Reject.</summary>
    public void ShowVacation(VacationPrompt prompt)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        try
        {
            Subscribe();
            var id = prompt.Id.ToString("N");
            var start = TimeZoneInfo.ConvertTime(prompt.Candidate.Start, TimeZoneInfo.Local);
            new ToastContentBuilder()
                .AddArgument("id", id)
                .AddText(Strings.VacationToast(prompt.Candidate.Subject))
                .AddText($"{prompt.Candidate.Organizer} · {start:dd.MM. HH:mm}")
                .AddButton(new ToastButton().SetContent(Strings.VacationToastDecline).AddArgument("id", id).AddArgument("action", "approve").SetBackgroundActivation())
                .AddButton(new ToastButton().SetContent(Strings.VacationToastEdit).AddArgument("id", id).AddArgument("action", "edit").SetBackgroundActivation())
                .AddButton(new ToastButton().SetContent(Strings.ApprovalDeny).AddArgument("id", id).AddArgument("action", "deny").SetBackgroundActivation())
                .Show(toast =>
                {
                    toast.Tag = Tag(prompt.Id);
                    toast.Group = Group;
                    toast.ExpirationTime = prompt.ExpiresAt;
                });
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException or ArgumentException)
        {
            LogToastFailed(_logger, ex);
        }
    }

    public void Show(ApprovalRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            // The library registers this exe under HKCU (AUMID + COM activator) on first use; only then (decision 0014).
            Subscribe();
            var details = string.Join(" · ", new[] { request.To.Count > 0 ? string.Join(", ", request.To) : null, request.Subject }.Where(s => !string.IsNullOrWhiteSpace(s)));
            new ToastContentBuilder()
                .AddArgument("id", request.Id.ToString("N"))
                .AddText(Strings.Headline(request.Client, request.Tool))
                .AddText(details)
                .AddButton(new ToastButton().SetContent(Strings.ApprovalApprove).AddArgument("id", request.Id.ToString("N")).AddArgument("action", "approve").SetBackgroundActivation())
                .AddButton(new ToastButton().SetContent(Strings.ApprovalDeny).AddArgument("id", request.Id.ToString("N")).AddArgument("action", "deny").SetBackgroundActivation())
                .Show(toast =>
                {
                    toast.Tag = Tag(request.Id);
                    toast.Group = Group;
                    toast.ExpirationTime = request.ExpiresAt;
                });
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException or ArgumentException)
        {
            LogToastFailed(_logger, ex);
        }
    }

    public void Remove(Guid id)
    {
        if (!_subscribed)
        {
            return;
        }

        try
        {
            ToastNotificationManagerCompat.History.Remove(Tag(id), Group);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException or ArgumentException)
        {
            LogToastFailed(_logger, ex);
        }
    }

    public void Dispose()
    {
        if (_subscribed)
        {
            ToastNotificationManagerCompat.OnActivated -= OnActivated;
        }
    }

    private void Subscribe()
    {
        lock (_gate)
        {
            if (!_subscribed)
            {
                ToastNotificationManagerCompat.OnActivated += OnActivated;
                _subscribed = true;
            }
        }
    }

    private void OnActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        var args = ToastArguments.Parse(e.Argument);
        if (!args.TryGetValue("id", out var idText) || !Guid.TryParseExact(idText, "N", out var id))
        {
            return;
        }

        if (!args.TryGetValue("action", out var action))
        {
            Opened?.Invoke(this, EventArgs.Empty);
        }
        else if (action == "edit")
        {
            EditRequested?.Invoke(this, id);
        }
        else
        {
            Answered?.Invoke(this, new ToastAnswer(id, action == "approve"));
        }
    }

    /// <summary>Tags are limited to 16 characters.</summary>
    private static string Tag(Guid id) => id.ToString("N")[..16];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Toast could not be shown or removed")]
    private static partial void LogToastFailed(ILogger logger, Exception exception);
}

internal sealed record ToastAnswer(Guid Id, bool Approved);
