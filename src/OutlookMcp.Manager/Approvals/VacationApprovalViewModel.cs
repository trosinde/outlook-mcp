using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OutlookMcp.Core.Tools;
using OutlookMcp.Core.Vacation;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Resources;

namespace OutlookMcp.Manager.Approvals;

/// <summary>Artboard 12: invitation, vacation and the editable decline text with the countdown.</summary>
internal sealed partial class VacationApprovalViewModel : ObservableObject, IDisposable
{
    private readonly VacationPrompt _prompt;
    private readonly ApprovalService _service;
    private readonly TimeProvider _time;
    private readonly ITimer _ticker;

    public VacationApprovalViewModel(VacationPrompt prompt, ApprovalService service, TimeProvider time, UiDispatcher ui)
    {
        _prompt = prompt;
        _service = service;
        _time = time;
        Text = prompt.Text;
        Remaining = Strings.ExpiresIn(Left());
        _ticker = time.CreateTimer(_ => ui.Post(() => Remaining = Strings.ExpiresIn(Left())), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    public string Subject => _prompt.Candidate.Subject ?? "–";

    public string Organizer => _prompt.Candidate.Organizer ?? "–";

    public string When
    {
        get
        {
            var start = TimeZoneInfo.ConvertTime(_prompt.Candidate.Start, TimeZoneInfo.Local);
            var end = TimeZoneInfo.ConvertTime(_prompt.Candidate.End, TimeZoneInfo.Local);
            return string.Create(CultureInfo.InvariantCulture, $"{start:dd.MM.yyyy HH:mm}–{end:HH:mm}");
        }
    }

    public string Vacation => VacationText.Period(_prompt.Candidate.Period) + " · " + string.Join(", ", _prompt.Candidate.Period.Rules);

    /// <summary>Editable; Approve sends exactly this text.</summary>
    [ObservableProperty]
    public partial string Text { get; set; }

    [ObservableProperty]
    public partial string Remaining { get; private set; }

    [RelayCommand]
    private void Approve() => _service.Answer(_prompt.Id, ApprovalAnswer.Approved, Text);

    [RelayCommand]
    private void Deny() => _service.Answer(_prompt.Id, ApprovalAnswer.Denied);

    /// <summary>Closing without an answer is not a Reject: the invitation is offered again on a later day.</summary>
    public void WindowClosed() => _service.Answer(_prompt.Id, ApprovalAnswer.TimedOut);

    public void Dispose() => _ticker.Dispose();

    private TimeSpan Left()
    {
        var left = _prompt.ExpiresAt - _time.GetUtcNow();
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }
}

/// <summary>Date texts shared by the pop-up and the page.</summary>
internal static class VacationText
{
    public static string Period(VacationPeriod period) =>
        string.Create(CultureInfo.InvariantCulture, $"{period.FirstDay:dd.MM.yyyy}–{period.LastDay:dd.MM.yyyy}");
}
