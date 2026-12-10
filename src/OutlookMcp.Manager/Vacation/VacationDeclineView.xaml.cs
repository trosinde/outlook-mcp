using System.Windows;
using System.Windows.Controls;
using OutlookMcp.Core.Configuration;

namespace OutlookMcp.Manager.Vacation;

/// <summary>View only; page "Vacation decline" of the main window. Decisions are in <see cref="VacationDeclineViewModel"/>.</summary>
internal sealed partial class VacationDeclineView : UserControl
{
    public VacationDeclineView()
    {
        InitializeComponent();
    }

    private VacationDeclineViewModel ViewModel => (VacationDeclineViewModel)DataContext;

    private void OnModeLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: VacationMode mode } radio)
        {
            radio.IsChecked = mode == ViewModel.Mode;
        }
    }

    private void OnModeChecked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: VacationMode mode } && DataContext is VacationDeclineViewModel viewModel)
        {
            viewModel.Mode = mode;
        }
    }

    /// <summary>Inserts the placeholder at the caret of the template box.</summary>
    private void OnInsertPlaceholder(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string placeholder })
        {
            var caret = TemplateBox.CaretIndex;
            TemplateBox.SelectedText = placeholder;
            TemplateBox.CaretIndex = caret + placeholder.Length;
            TemplateBox.Focus();
        }
    }
}
