namespace OutlookMcp.Manager.Shell;

/// <summary>Pages of the main window, in navigation order (ui spec).</summary>
internal enum PageKey
{
    Overview,
    Accounts,
    Clients,
    Permissions,
    Log,
    Vacation,
    Settings,
}

/// <summary>Opens the main window on a page; used by the tray and by pages that link to other pages.</summary>
internal interface IWindowService
{
    /// <summary>Shows the window on <paramref name="page"/>. Any thread.</summary>
    void Show(PageKey page);

    /// <summary>Opens Log filtered on the vacation helper ("Recent declines").</summary>
    void ShowVacationLog();
}

/// <summary>Creates the window on first use and keeps it; closing only hides it (ui spec: tray entry point).</summary>
internal sealed class WindowService(MainViewModel main, Platform.UiDispatcher ui) : IWindowService
{
    private MainWindow? _window;

    /// <summary>The window, once it was shown (screenshot tool).</summary>
    public MainWindow? Window => _window;

    public void Show(PageKey page) => ui.Post(() =>
    {
        main.Navigate(page);
        ShowWindow();
    });

    public void ShowVacationLog() => ui.Post(() =>
    {
        main.Log.FilterVacation();
        main.Navigate(PageKey.Log);
        ShowWindow();
    });

    /// <summary>Exit: the window may close for real.</summary>
    public void Close()
    {
        if (_window is not null)
        {
            _window.AllowClose = true;
            _window.Close();
        }
    }

    private void ShowWindow()
    {
        _window ??= new MainWindow { DataContext = main };
        _window.ShowAndActivate();
    }
}
