using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using OutlookMcp.Core;
using OutlookMcp.Core.Tools;
using OutlookMcp.Core.Vacation;
using OutlookMcp.Manager.Platform;

namespace OutlookMcp.Manager.Approvals;

/// <summary>A window that shows one open approval.</summary>
internal interface IApprovalWindow
{
    void CloseQuietly();

    void BringToFront();
}

/// <summary>
/// Shows each approval request as dialog and toast; the first answer wins (decision 0014).
/// Without an answer the request expires at <see cref="ApprovalRequest.ExpiresAt"/> (spec section 5: 120 s).
/// Also asks for the vacation helper (artboard 12): pop-up with editable decline text and a toast.
/// </summary>
internal sealed partial class ApprovalService : IApprovalService, IVacationApprover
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
        toast.EditRequested += (_, id) => Show(id);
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

        var pending = new Pending();
        _pending[request.Id] = pending;
        PendingChanged?.Invoke(this, EventArgs.Empty);
        LogRequested(_logger, request.Tool, request.Client);

        _ui.Post(() => pending.Window = ApprovalWindow.Open(new ApprovalViewModel(request, this, _time, _ui)));
        _toast.Show(request);

        var answer = await WaitAsync(request.Id, pending, request.ExpiresAt, cancellationToken).ConfigureAwait(false);
        LogAnswered(_logger, request.Tool, answer);
        return answer;
    }

    /// <summary>Vacation helper, mode Ask: the text the user leaves in the pop-up is sent on Approve.</summary>
    public async Task<VacationAnswer> AskAsync(VacationPrompt prompt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        if (TestAnswer() is { } test)
        {
            if (test == ApprovalAnswer.TimedOut)
            {
                await Task.Delay(Remaining(prompt.ExpiresAt), _time, cancellationToken).ConfigureAwait(false);
            }

            return new VacationAnswer(test);
        }

        var pending = new Pending();
        _pending[prompt.Id] = pending;
        PendingChanged?.Invoke(this, EventArgs.Empty);
        LogRequested(_logger, VacationDeclineRunner.AuditTool, VacationDeclineRunner.AuditClient);

        _ui.Post(() =>
        {
            var viewModel = new VacationApprovalViewModel(prompt, this, _time, _ui);
            pending.CurrentText = () => viewModel.Text;
            pending.Window = VacationApprovalWindow.Open(viewModel);
        });
        _toast.ShowVacation(prompt);

        var answer = await WaitAsync(prompt.Id, pending, prompt.ExpiresAt, cancellationToken).ConfigureAwait(false);
        LogAnswered(_logger, VacationDeclineRunner.AuditTool, answer);
        return new VacationAnswer(answer, answer is ApprovalAnswer.Approved or ApprovalAnswer.ApprovedForSession ? pending.FinalText : null);
    }

    /// <summary>Called by the dialog, the toast, expiry or cancellation; only the first call counts.</summary>
    /// <param name="text">Vacation pop-up: the decline text as shown; null takes it from the open pop-up.</param>
    public void Answer(Guid id, ApprovalAnswer answer, string? text = null)
    {
        if (!_pending.TryRemove(id, out var pending))
        {
            return;
        }

        pending.FinalText = text ?? pending.CurrentText?.Invoke();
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

    private void Show(Guid id) => _ui.Post(() =>
    {
        if (_pending.TryGetValue(id, out var pending))
        {
            pending.Window?.BringToFront();
        }
    });

    private async Task<ApprovalAnswer> WaitAsync(Guid id, Pending pending, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        using var expiry = new CancellationTokenSource(Remaining(expiresAt), _time);
        using var onExpiry = expiry.Token.Register(() => Answer(id, ApprovalAnswer.TimedOut));
        using var onCancel = cancellationToken.Register(() => Answer(id, ApprovalAnswer.Denied));
        return await pending.Answer.Task.ConfigureAwait(false);
    }

    private TimeSpan Remaining(ApprovalRequest request) => Remaining(request.ExpiresAt);

    private TimeSpan Remaining(DateTimeOffset expiresAt)
    {
        var left = expiresAt - _time.GetUtcNow();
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

    private sealed class Pending
    {
        public TaskCompletionSource<ApprovalAnswer> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IApprovalWindow? Window { get; set; }

        /// <summary>Reads the text of an open vacation pop-up (toast answers come from another thread).</summary>
        public Func<string?>? CurrentText { get; set; }

        public string? FinalText { get; set; }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Approval requested for {Tool} by {Client}")]
    private static partial void LogRequested(ILogger logger, string tool, string client);

    [LoggerMessage(Level = LogLevel.Information, Message = "Approval for {Tool}: {Answer}")]
    private static partial void LogAnswered(ILogger logger, string tool, ApprovalAnswer answer);
}
