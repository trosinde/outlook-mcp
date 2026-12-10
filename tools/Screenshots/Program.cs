using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using H.NotifyIcon;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Tools;
using OutlookMcp.Core.Vacation;
using OutlookMcp.Manager.Approvals;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Vacation;

namespace OutlookMcp.Screenshots;

/// <summary>
/// Renders the real Manager views with placeholder data (see <see cref="Fixture"/>) to docs/manual/images/*.png.
/// Usage: OutlookMcp.Screenshots.exe [repository root]. Exit code 1 when a view fails to render.
/// </summary>
internal static class Program
{
    /// <summary>Pixels per DIP: 2 gives sharp images; the manual shows them at half size.</summary>
    private const double Scale = 2.0;

    [STAThread]
    public static int Main(string[] args)
    {
        var root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
        var images = Path.Combine(root, "docs", "manual", "images");
        var assets = Path.Combine(root, "docs", "assets");
        if (!Directory.Exists(images) || !Directory.Exists(assets))
        {
            Console.Error.WriteLine($"docs/manual/images or docs/assets not found below {root}.");
            return 2;
        }

        // A test instance never touches a running Manager (toast registration, pipe).
        Environment.SetEnvironmentVariable("OUTLOOKMCP_INSTANCE", "screenshots");

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, ThemeMode = ThemeMode.Light };
        var exit = 0;
        app.Startup += async (_, _) =>
        {
            try
            {
                await RunAsync(images, assets);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                exit = 1;
            }
            finally
            {
                app.Shutdown(exit);
            }
        };
        app.Run();
        return exit;
    }

    private static async Task RunAsync(string images, string assets)
    {
        var ui = new UiDispatcher(Dispatcher.CurrentDispatcher);
        await using var fx = await Fixture.CreateAsync(ui);
        var scan = fx.Vacation.LastResult?.Scan ?? throw new InvalidOperationException("No scan result.");
        var candidate = scan.Candidates.OrderBy(c => c.Start).FirstOrDefault(c => c.Subject == "Review Architektur")
            ?? throw new InvalidOperationException("Candidate missing.");

        // Page "Vacation decline": shown in mode Ask (not saved, so no pop-ups open).
        var page = new VacationDeclineViewModel(fx.Settings, fx.Vacation, ui, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance) { Mode = VacationMode.Ask };
        VacationDeclineWindow.ShowSingle(() => page);
        var pageWindow = VacationDeclineWindow.Current!;
        await Fixture.WaitAsync(() => page.HasRecent && page.HasCandidates, "page data");
        await SettleAsync();
        var pageShot = await RenderDetachedAsync(pageWindow, 1080, 830, Path.Combine(images, "vacation-page.png"));
        pageWindow.Close();

        // Pop-up of mode Ask (artboard 12).
        var vacation = fx.Settings.Current.VacationDecline;
        var text = fx.Vacation.Preview(vacation, candidate)?.Text ?? string.Empty;
        var prompt = new VacationPrompt(Guid.NewGuid(), candidate, text, DateTimeOffset.UtcNow.AddSeconds(107));
        var popup = VacationApprovalWindow.Open(new VacationApprovalViewModel(prompt, fx.Approvals, TimeProvider.System, ui));
        await SettleAsync();
        var popupShot = await RenderDetachedAsync(popup, 560, null, Path.Combine(images, "vacation-approval.png"));
        popup.CloseQuietly();

        // Approval dialog of an MCP tool.
        var request = new ApprovalRequest(Guid.NewGuid(), "outlook_mail_send", "Claude Code", "Erika Beispiel", ["max.muster@example.com"], [],
            "Angebot Projekt X", "Hallo Max, anbei das Angebot für Projekt X wie besprochen …", DateTimeOffset.UtcNow.AddSeconds(107));
        var dialog = ApprovalWindow.Open(new ApprovalViewModel(request, fx.Approvals, TimeProvider.System, ui));
        await SettleAsync();
        var dialogShot = await RenderDetachedAsync(dialog, 480, null, Path.Combine(images, "approval.png"));
        dialog.CloseQuietly();

        // Tray menu: the real ContextMenu of TrayResources.xaml, shown inside a plain host instead of the popup.
        var tray = fx.Tray();
        await SettleAsync();
        var resources = new ResourceDictionary { Source = new Uri("pack://application:,,,/OutlookMcpManager;component/Tray/TrayResources.xaml", UriKind.Absolute) };
        var icon = (TaskbarIcon)resources["TrayIcon"];
        var menu = icon.ContextMenu ?? throw new InvalidOperationException("Tray menu missing.");
        icon.ContextMenu = null;
        menu.DataContext = tray;
        menu.Placement = PlacementMode.AbsolutePoint;
        menu.HorizontalOffset = 40;
        menu.VerticalOffset = 40;
        menu.IsOpen = true;
        await SettleAsync();
        var trayShot = Render(menu);
        Save(trayShot, Path.Combine(images, "tray.png"));
        menu.IsOpen = false;
        icon.Dispose();

        // README pictures (docs/assets): the same views on a light background, as in the other MCP servers.
        Save(Compose(1500, 930,
            (Framed(pageShot, "Outlook MCP Manager – Vacation decline"), 30, 30),
            (Shadowed(trayShot), 1170, 40),
            (Framed(popupShot, "Vacation decline"), 900, 420)), Path.Combine(assets, "hero.png"));
        Save(Compose(900, 560,
            (Shadowed(trayShot), 30, 40),
            (Framed(dialogShot, "Approval required"), 380, 40)), Path.Combine(assets, "feature-approval.png"));
        Save(Compose(1140, 890, (Framed(pageShot, "Outlook MCP Manager – Vacation decline"), 30, 30)), Path.Combine(assets, "feature-vacation.png"));
        Save(Compose(620, 560, (Framed(popupShot, "Vacation decline"), 30, 30)), Path.Combine(assets, "feature-ask.png"));
        Save(Compose(360, 440, (Shadowed(trayShot), 30, 30)), Path.Combine(assets, "feature-tray.png"));
    }

    /// <summary>A rendered view inside a simple window frame with a title bar and a shadow.</summary>
    private static FrameworkElement Framed(BitmapSource shot, string title)
    {
        var panel = new DockPanel { Background = Brushes.White };
        var bar = new Border
        {
            Height = 34,
            Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF3, 0xF3)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xE5, 0xE5, 0xE5)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = new TextBlock { Text = title, FontSize = 12, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.Black },
        };
        DockPanel.SetDock(bar, Dock.Top);
        panel.Children.Add(bar);
        panel.Children.Add(Image(shot));
        return new Border
        {
            Child = panel,
            CornerRadius = new CornerRadius(8),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xD0, 0xD0, 0xD0)),
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Effect = Shadow(),
        };
    }

    private static FrameworkElement Shadowed(BitmapSource shot)
    {
        var image = Image(shot);
        image.Effect = Shadow();
        return image;
    }

    private static Image Image(BitmapSource shot) =>
        new() { Source = shot, Width = shot.PixelWidth / Scale, Height = shot.PixelHeight / Scale, Stretch = Stretch.Fill, SnapsToDevicePixels = true };

    private static System.Windows.Media.Effects.DropShadowEffect Shadow() =>
        new() { BlurRadius = 24, ShadowDepth = 4, Direction = 270, Opacity = 0.22, Color = Colors.Black };

    /// <summary>Places the parts on a light gradient and renders the whole picture.</summary>
    private static RenderTargetBitmap Compose(double width, double height, params (FrameworkElement Part, double X, double Y)[] parts)
    {
        var canvas = new Canvas
        {
            Width = width,
            Height = height,
            Background = new LinearGradientBrush(Color.FromRgb(0xE8, 0xF1, 0xFB), Color.FromRgb(0xF7, 0xFA, 0xFE), 45),
        };
        foreach (var (part, x, y) in parts)
        {
            Canvas.SetLeft(part, x);
            Canvas.SetTop(part, y);
            canvas.Children.Add(part);
        }

        canvas.Measure(new Size(width, height));
        canvas.Arrange(new Rect(0, 0, width, height));
        canvas.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)(width * Scale), (int)(height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bitmap.Render(canvas);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Moves the window's content into a borderless host of a fixed size outside the screen: the runner's screen is
    /// small and Windows shrinks a normal window to it.
    /// </summary>
    private static async Task<RenderTargetBitmap> RenderDetachedAsync(Window window, double width, double? height, string path)
    {
        var content = (FrameworkElement)window.Content;
        window.Content = null;
        var host = new Border
        {
            Child = content,
            Width = width,
            Height = height ?? double.NaN,
            DataContext = window.DataContext,
            Background = window.Background,
            UseLayoutRounding = true,
        };
        TextElement.SetFontFamily(host, window.FontFamily);
        TextElement.SetForeground(host, window.Foreground);
        foreach (var key in window.Resources.Keys)
        {
            host.Resources[key] = window.Resources[key];
        }

        using var source = new HwndSource(new HwndSourceParameters("OutlookMcp screenshots", (int)width, (int)(height ?? 400))
        {
            PositionX = -20000,
            PositionY = -20000,
            WindowStyle = unchecked((int)0x90000000), // WS_POPUP | WS_VISIBLE
            ExtendedWindowStyle = 0x00000080, // WS_EX_TOOLWINDOW: not in the taskbar
        })
        {
            RootVisual = host,
            SizeToContent = height is null ? SizeToContent.Height : SizeToContent.Manual,
        };
        await SettleAsync();
        var shot = Render(host);
        Save(shot, path);
        source.RootVisual = null;
        host.Child = null;
        window.Content = content;
        return shot;
    }

    private static async Task SettleAsync()
    {
        for (var i = 0; i < 5; i++)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Task.Delay(100);
        }
    }

    private static RenderTargetBitmap Render(FrameworkElement element)
    {
        element.UpdateLayout();
        var width = Math.Ceiling(element.ActualWidth);
        var height = Math.Ceiling(element.ActualHeight);
        if (width < 1 || height < 1)
        {
            throw new InvalidOperationException($"{element.GetType().Name} has no size.");
        }

        var bitmap = new RenderTargetBitmap((int)(width * Scale), (int)(height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        var background = new DrawingVisual();
        using (var dc = background.RenderOpen())
        {
            var brush = (element as Control)?.Background ?? (Window.GetWindow(element)?.Background) ?? Brushes.White;
            dc.DrawRectangle(brush, null, new Rect(0, 0, width, height));
        }

        bitmap.Render(background);
        bitmap.Render(element);
        bitmap.Freeze();
        return bitmap;
    }

    private static void Save(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        Console.WriteLine($"Wrote {path} ({bitmap.PixelWidth}×{bitmap.PixelHeight})");
    }
}
