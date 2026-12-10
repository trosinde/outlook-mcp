using System.Windows;

namespace OutlookMcp.Manager.Approvals;

/// <summary>View only: opening, closing and bringing to front. Decisions are in <see cref="ApprovalViewModel"/>.</summary>
internal sealed partial class ApprovalWindow : Window, IApprovalWindow
{
    private bool _closedByService;

    private ApprovalWindow(ApprovalViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Closed += (_, _) =>
        {
            if (!_closedByService)
            {
                viewModel.WindowClosed();
            }

            viewModel.Dispose();
        };
    }

    public static ApprovalWindow Open(ApprovalViewModel viewModel)
    {
        var window = new ApprovalWindow(viewModel);
        window.Show();
        window.Activate();
        return window;
    }

    public void CloseQuietly()
    {
        _closedByService = true;
        Close();
    }

    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }
}
