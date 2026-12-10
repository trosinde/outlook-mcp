using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core;
using OutlookMcp.Core.Tools;
using OutlookMcp.Manager.Platform;

namespace OutlookMcp.Manager.Approvals;

/// <summary>
/// Shows each approval request as dialog and toast; the first answer wins (decision 0014).
/// Without an answer the request expires at <see cref="ApprovalRequest.ExpiresAt"/> (spec section 5: 120 s).
/// </summary>
internal sealed partial class ApprovalService : IApprovalService
{
    private readonly UiDispatcher _ui;
    private readonly ToastNotifier _toast;
    private readonly TimeProvider _time;
    private readonly ILogger<ApprovalService> _logger;

    public ApprovalService(UiDispatcher ui, ToastNotifier toast, TimeProvider time, ILogger<ApprovalService> logger)
    {
        _ui = ui;
        _toast = toast;
        _time = time;
        _logger = logger;
        toast.Answered += (_, a) => Answer(a.Id, a.Approved ? ApprovalAnswer.Approved : ApprovalAnswer.Denied);
        toast.Opened += (_, _) => ShowAll();
    }

    /// <summary>Test hook, honoured only for test instances (OUTLOOKMCP_INSTANCE set): "deny" or "timeout". It can never approve.</summary>
    public const string TestEnvironmentVariable = "OUTLOOKMCP_TEST_APPROVAL";

    private readonly ConcurrentDictionary<Guid, Pending> _pending = new();

    /// <summary>Raised whenever a request starts or ends; any thread.</summary>
    public event EventHandler? PendingChanged;

    public int PendingCount => _pending.Count;

    public async Task<ApprovalAnswer> RequestAsync(ApprovalRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (TestAnswer() is { } test)
        {
            if (test == ApprovalAnswer.TimedOut)
            {
                await Task.Delay(Remaining(request), _time, cancellationToken).ConfigureAwait(false);
            }

            return test;
        }

        var pending = new Pending(request);
        _pending[request.Id] = pending;
        PendingChanged?.Invoke(this, EventArgs.Empty);
        LogRequested(_logger, request.Tool, request.Client);

        _ui.Post(() => pending.Window = ApprovalWindow.Open(new ApprovalViewModel(request, this, _time, _ui)));
        _toast.Show(request);

        using var expiry = new CancellationTokenSource(Remaining(request), _time);
        using var onExpiry = expiry.Token.Register(() => Answer(request.Id, ApprovalAnswer.TimedOut));
        using var onCancel = cancellationToken.Register(() => Answer(request.Id, ApprovalAnswer.Denied));
        var answer = await pending.Answer.Task.ConfigureAwait(false);
        LogAnswered(_logger, request.Tool, answer);
        return answer;
    }

    /// <summary>Called by the dialog, the toast, expiry or cancellation; only the first call counts.</summary>
    public void Answer(Guid id, ApprovalAnswer answer)
    {
        if (!_pending.TryRemove(id, out var pending))
        {
            return;
        }

        pending.Answer.TrySetResult(answer);
        _toast.Remove(id);
        _ui.Post(() => pending.Window?.CloseQuietly());
        PendingChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Brings all open approval dialogs to the front (tray "Pending approvals").</summary>
    public void ShowAll() => _ui.Post(() =>
    {
        foreach (var pending in _pending.Values)
        {
            pending.Window?.BringToFront();
        }
    });

    private TimeSpan Remaining(ApprovalRequest request)
    {
        var left = request.ExpiresAt - _time.GetUtcNow();
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    private static ApprovalAnswer? TestAnswer()
    {
        if (InstanceName.FromEnvironment() is null)
        {
            return null; // never in a real installation
        }

        return Environment.GetEnvironmentVariable(TestEnvironmentVariable)?.Trim().ToLowerInvariant() switch
        {
            "deny" => ApprovalAnswer.Denied,
            "timeout" => ApprovalAnswer.TimedOut,
            _ => null,
        };
    }

    private sealed class Pending(ApprovalRequest request)
    {
        public ApprovalRequest Request { get; } = request;

        public TaskCompletionSource<ApprovalAnswer> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ApprovalWindow? Window { get; set; }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Approval requested for {Tool} by {Client}")]
    private static partial void LogRequested(ILogger logger, string tool, string client);

    [LoggerMessage(Level = LogLevel.Information, Message = "Approval for {Tool}: {Answer}")]
    private static partial void LogAnswered(ILogger logger, string tool, ApprovalAnswer answer);
}
