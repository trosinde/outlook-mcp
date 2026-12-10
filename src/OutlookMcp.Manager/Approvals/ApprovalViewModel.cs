using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OutlookMcp.Core.Tools;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Resources;

namespace OutlookMcp.Manager.Approvals;

/// <summary>Screen 8 of the UI template: what is asked, who asks, and the countdown.</summary>
internal sealed partial class ApprovalViewModel : ObservableObject, IDisposable
{
    private readonly ApprovalRequest _request;
    private readonly ApprovalService _service;
    private readonly TimeProvider _time;
    private readonly ITimer _ticker;

    public ApprovalViewModel(ApprovalRequest request, ApprovalService service, TimeProvider time, UiDispatcher ui)
    {
        _request = request;
        _service = service;
        _time = time;
        Remaining = Strings.ExpiresIn(Left());
        _ticker = time.CreateTimer(_ => ui.Post(() => Remaining = Strings.ExpiresIn(Left())), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    public string Headline => Strings.Headline(_request.Client, _request.Tool);

    public string Tool => _request.Tool;

    public string? Account => _request.Account;

    public string To => string.Join(", ", _request.To);

    public string Cc => _request.Cc.Count == 0 ? "–" : string.Join(", ", _request.Cc);

    public string Subject => _request.Subject ?? "–";

    public string? TextStart => _request.TextStart;

    public bool HasText => !string.IsNullOrWhiteSpace(_request.TextStart);

    /// <summary>Whole text, shown after "View in window".</summary>
    public string FullText => _request.FullText ?? _request.TextStart ?? string.Empty;

    /// <summary>"View in window" opens the dialog wide, resizable and with the whole text (permissions spec).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowWidth))]
    public partial bool IsDetailed { get; private set; }

    public double WindowWidth => IsDetailed ? 760 : 480;

    public bool HasRecipients => _request.To.Count + _request.Cc.Count > 0;

    [ObservableProperty]
    public partial bool AllowForSession { get; set; }

    [ObservableProperty]
    public partial string Remaining { get; private set; }

    [RelayCommand]
    private void Approve() => _service.Answer(_request.Id, AllowForSession ? ApprovalAnswer.ApprovedForSession : ApprovalAnswer.Approved);

    [RelayCommand]
    private void ViewInWindow() => IsDetailed = true;

    [RelayCommand]
    private void Deny() => _service.Answer(_request.Id, ApprovalAnswer.Denied);

    /// <summary>Closing the window without an answer rejects (nothing may run without an explicit yes).</summary>
    public void WindowClosed() => _service.Answer(_request.Id, ApprovalAnswer.Denied);

    public void Dispose() => _ticker.Dispose();

    private TimeSpan Left()
    {
        var left = _request.ExpiresAt - _time.GetUtcNow();
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }
}
