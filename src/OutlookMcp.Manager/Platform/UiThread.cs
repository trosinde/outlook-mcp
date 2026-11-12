using System.Windows.Threading;

namespace OutlookMcp.Manager.Platform;

/// <summary>Moves work onto the WPF thread.</summary>
internal sealed class UiDispatcher(Dispatcher dispatcher)
{
    public void Post(Action action) => dispatcher.BeginInvoke(action);
}

internal interface IAppShutdown
{
    void Request();
}

/// <summary>Ends the WPF loop; <see cref="Program"/> then stops the host.</summary>
internal sealed class AppShutdown(App app) : IAppShutdown
{
    public void Request() => app.Dispatcher.BeginInvoke(app.Shutdown);
}
