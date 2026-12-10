using System.Windows;

namespace OutlookMcp.Manager.Approvals;

/// <summary>View only. Decisions are in <see cref="VacationApprovalViewModel"/>.</summary>
internal sealed partial class VacationApprovalWindow : Window, IApprovalWindow
{
    private bool _closedByService;

    private VacationApprovalWindow(VacationApprovalViewModel viewModel)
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

    public static VacationApprovalWindow Open(VacationApprovalViewModel viewModel)
    {
        var window = new VacationApprovalWindow(viewModel);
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
