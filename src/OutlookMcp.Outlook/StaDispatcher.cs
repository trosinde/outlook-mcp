using System.Windows.Threading;

namespace OutlookMcp.Outlook;

/// <summary>One STA thread with a WPF message pump. All COM calls run here, never on the thread pool (spec section 3).</summary>
internal sealed class StaDispatcher : IDisposable
{
    private readonly Thread _thread;
    private readonly Dispatcher _dispatcher;

    public StaDispatcher(string name)
    {
        using var ready = new ManualResetEventSlim();
        Dispatcher? dispatcher = null;
        _thread = new Thread(() =>
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = name,
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait();
        _dispatcher = dispatcher!;
    }

    public int ManagedThreadId => _thread.ManagedThreadId;

    public Task<T> InvokeAsync<T>(Func<T> work) => _dispatcher.InvokeAsync(work).Task;

    public void Dispose()
    {
        _dispatcher.InvokeShutdown();
        _thread.Join(TimeSpan.FromSeconds(5));
    }
}
