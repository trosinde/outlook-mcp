using System.Windows;
using System.Windows.Controls;
using OutlookMcp.Core.Configuration;

namespace OutlookMcp.Manager.Vacation;

/// <summary>View only; one window at a time. Decisions are in <see cref="VacationDeclineViewModel"/>.</summary>
internal sealed partial class VacationDeclineWindow : Window
{
    private static VacationDeclineWindow? _open;

    private VacationDeclineWindow(VacationDeclineViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Closed += (_, _) =>
        {
            viewModel.Dispose();
            _open = null;
        };
    }

    /// <summary>The open page, if any (screenshot tool).</summary>
    internal static VacationDeclineWindow? Current => _open;

    private VacationDeclineViewModel ViewModel => (VacationDeclineViewModel)DataContext;

    /// <summary>Shows the page or brings the open one to the front. UI thread only.</summary>
    public static void ShowSingle(Func<VacationDeclineViewModel> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        if (_open is null)
        {
            _open = new VacationDeclineWindow(create());
            _open.Show();
        }

        if (_open.WindowState == WindowState.Minimized)
        {
            _open.WindowState = WindowState.Normal;
        }

        _open.Activate();
    }

    private void OnModeLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: VacationMode mode } radio)
        {
            radio.IsChecked = mode == ViewModel.Mode;
        }
    }

    private void OnModeChecked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: VacationMode mode })
        {
            ViewModel.Mode = mode;
        }
    }

    /// <summary>Inserts the placeholder at the caret of the template box.</summary>
    private void OnInsertPlaceholder(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Content: string placeholder })
        {
            var caret = TemplateBox.CaretIndex;
            TemplateBox.SelectedText = placeholder;
            TemplateBox.CaretIndex = caret + placeholder.Length;
            TemplateBox.Focus();
        }
    }
}
