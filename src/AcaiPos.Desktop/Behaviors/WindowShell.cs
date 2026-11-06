using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace AcaiPos.Desktop.Behaviors;

public enum WindowShellAction
{
    None,
    Minimize,
    ToggleMaximize,
    Close
}

/// <summary>
/// Janela sem a barra de título do sistema: cabe na área útil do monitor,
/// arrasta pelo cabeçalho e oferece minimizar, maximizar e fechar.
/// </summary>
public static class WindowShell
{
    private const int WmGetMinMaxInfo = 0x0024;
    private const uint MonitorDefaultToNearest = 2;

    public static readonly DependencyProperty FitWorkAreaProperty =
        DependencyProperty.RegisterAttached(
            "FitWorkArea",
            typeof(bool),
            typeof(WindowShell),
            new PropertyMetadata(false, OnFitWorkAreaChanged));

    public static readonly DependencyProperty DragSurfaceProperty =
        DependencyProperty.RegisterAttached(
            "DragSurface",
            typeof(bool),
            typeof(WindowShell),
            new PropertyMetadata(false, OnDragSurfaceChanged));

    public static readonly DependencyProperty ActionProperty =
        DependencyProperty.RegisterAttached(
            "Action",
            typeof(WindowShellAction),
            typeof(WindowShell),
            new PropertyMetadata(WindowShellAction.None, OnActionChanged));

    public static readonly DependencyProperty TogglesPopupProperty =
        DependencyProperty.RegisterAttached(
            "TogglesPopup",
            typeof(Popup),
            typeof(WindowShell),
            new PropertyMetadata(null, OnTogglesPopupChanged));

    public static readonly DependencyProperty ShowsMaximizeCaptionProperty =
        DependencyProperty.RegisterAttached(
            "ShowsMaximizeCaption",
            typeof(bool),
            typeof(WindowShell),
            new PropertyMetadata(false, OnShowsMaximizeCaptionChanged));

    private static readonly DependencyProperty CaptionWindowProperty =
        DependencyProperty.RegisterAttached(
            "CaptionWindow",
            typeof(Window),
            typeof(WindowShell));

    private static readonly DependencyProperty CaptionHandlerProperty =
        DependencyProperty.RegisterAttached(
            "CaptionHandler",
            typeof(EventHandler),
            typeof(WindowShell));

    public static bool GetFitWorkArea(DependencyObject element)
        => (bool)element.GetValue(FitWorkAreaProperty);

    public static void SetFitWorkArea(DependencyObject element, bool value)
        => element.SetValue(FitWorkAreaProperty, value);

    public static bool GetDragSurface(DependencyObject element)
        => (bool)element.GetValue(DragSurfaceProperty);

    public static void SetDragSurface(DependencyObject element, bool value)
        => element.SetValue(DragSurfaceProperty, value);

    public static WindowShellAction GetAction(DependencyObject element)
        => (WindowShellAction)element.GetValue(ActionProperty);

    public static void SetAction(DependencyObject element, WindowShellAction value)
        => element.SetValue(ActionProperty, value);

    public static Popup? GetTogglesPopup(DependencyObject element)
        => (Popup?)element.GetValue(TogglesPopupProperty);

    public static void SetTogglesPopup(DependencyObject element, Popup? value)
        => element.SetValue(TogglesPopupProperty, value);

    public static bool GetShowsMaximizeCaption(DependencyObject element)
        => (bool)element.GetValue(ShowsMaximizeCaptionProperty);

    public static void SetShowsMaximizeCaption(DependencyObject element, bool value)
        => element.SetValue(ShowsMaximizeCaptionProperty, value);

    private static void OnFitWorkAreaChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Window window || e.NewValue is not true)
            return;

        window.SourceInitialized += (_, _) =>
        {
            if (PresentationSource.FromVisual(window) is HwndSource source)
                source.AddHook((hwnd, msg, _, lParam, ref handled) => Hook(window, hwnd, msg, lParam, ref handled));
        };
        window.StateChanged += (_, _) => SyncResizeBorder(window);
        if (window.IsLoaded)
            SyncResizeBorder(window);
        else
            window.Loaded += (_, _) => SyncResizeBorder(window);
    }

    private static void SyncResizeBorder(Window window)
    {
        var chrome = WindowChrome.GetWindowChrome(window);
        if (chrome is null)
            return;

        chrome.ResizeBorderThickness = window.WindowState == WindowState.Maximized
            ? new Thickness(0)
            : new Thickness(6);
    }

    private static IntPtr Hook(Window window, IntPtr hwnd, int msg, IntPtr lParam, ref bool handled)
    {
        if (msg != WmGetMinMaxInfo)
            return IntPtr.Zero;

        ApplyWorkArea(window, hwnd, lParam);
        handled = true;
        return IntPtr.Zero;
    }

    private static void ApplyWorkArea(Window window, IntPtr hwnd, IntPtr lParam)
    {
        var mmi = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
            return;

        var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
            return;

        var work = info.rcWork;
        var monitorRect = info.rcMonitor;
        mmi.ptMaxPosition.x = work.left - monitorRect.left;
        mmi.ptMaxPosition.y = work.top - monitorRect.top;
        mmi.ptMaxSize.x = work.right - work.left;
        mmi.ptMaxSize.y = work.bottom - work.top;
        mmi.ptMaxTrackSize.x = mmi.ptMaxSize.x;
        mmi.ptMaxTrackSize.y = mmi.ptMaxSize.y;

        if (HwndSource.FromHwnd(hwnd)?.CompositionTarget is { } target)
        {
            var device = target.TransformToDevice.Transform(new Point(window.MinWidth, window.MinHeight));
            mmi.ptMinTrackSize.x = (int)Math.Ceiling(device.X);
            mmi.ptMinTrackSize.y = (int)Math.Ceiling(device.Y);
        }

        Marshal.StructureToPtr(mmi, lParam, true);
    }

    private static void OnDragSurfaceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
            return;

        if (e.NewValue is true)
            element.PreviewMouseLeftButtonDown += OnDragMouseDown;
        else
            element.PreviewMouseLeftButtonDown -= OnDragMouseDown;
    }

    private static void OnDragMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not DependencyObject surface || IsInteractive(e.OriginalSource as DependencyObject))
            return;

        var window = Window.GetWindow(surface);
        if (window is null)
            return;

        if (e.ClickCount >= 2)
        {
            ToggleMaximize(window);
            e.Handled = true;
            return;
        }

        if (window.WindowState == WindowState.Maximized || e.LeftButton != MouseButtonState.Pressed)
            return;

        try
        {
            window.DragMove();
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static bool IsInteractive(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ButtonBase or TextBoxBase or Selector or PasswordBox or ScrollBar)
                return true;

            source = source is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(source)
                : LogicalTreeHelper.GetParent(source);
        }

        return false;
    }

    private static void OnActionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ButtonBase button || e.NewValue is not WindowShellAction action || action == WindowShellAction.None)
            return;

        button.Click += (_, _) => Run(button, action);
    }

    private static void Run(ButtonBase button, WindowShellAction action)
    {
        var window = Window.GetWindow(button);
        if (window is null)
            return;

        CloseAncestorPopup(button);
        switch (action)
        {
            case WindowShellAction.Minimize:
                window.WindowState = WindowState.Minimized;
                break;
            case WindowShellAction.ToggleMaximize:
                ToggleMaximize(window);
                break;
            case WindowShellAction.Close:
                window.Close();
                break;
        }
    }

    private static void ToggleMaximize(Window window)
    {
        window.WindowState = window.WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private static void CloseAncestorPopup(DependencyObject start)
    {
        DependencyObject? current = start;
        while (current is not null)
        {
            if (current is Popup popup)
            {
                popup.IsOpen = false;
                return;
            }

            current = LogicalTreeHelper.GetParent(current);
        }
    }

    private static void OnTogglesPopupChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ToggleButton toggle || e.NewValue is not Popup popup)
            return;

        var openAtPress = false;
        toggle.PreviewMouseLeftButtonDown += (_, _) => openAtPress = popup.IsOpen;
        toggle.Click += (_, args) =>
        {
            var shouldOpen = !openAtPress;
            toggle.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                popup.IsOpen = shouldOpen;
                toggle.IsChecked = shouldOpen;
            });
            args.Handled = true;
        };
        popup.Closed += (_, _) => toggle.IsChecked = false;
    }

    private static void OnShowsMaximizeCaptionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock text || e.NewValue is not true)
            return;

        text.Loaded += (_, _) => HookCaption(text);
        if (text.IsLoaded)
            HookCaption(text);
    }

    private static void HookCaption(TextBlock text)
    {
        var window = Window.GetWindow(text);
        if (window is null)
            return;

        if (!ReferenceEquals(text.GetValue(CaptionWindowProperty), window))
        {
            if (text.GetValue(CaptionWindowProperty) is Window previous
                && text.GetValue(CaptionHandlerProperty) is EventHandler previousHandler)
                previous.StateChanged -= previousHandler;

            EventHandler handler = (_, _) => RefreshCaption(text);
            text.SetValue(CaptionWindowProperty, window);
            text.SetValue(CaptionHandlerProperty, handler);
            window.StateChanged += handler;
        }

        RefreshCaption(text);
    }

    private static void RefreshCaption(TextBlock text)
    {
        var window = Window.GetWindow(text) ?? text.GetValue(CaptionWindowProperty) as Window;
        if (window is null)
            return;

        text.Text = window.WindowState == WindowState.Maximized ? "Restaurar" : "Maximizar";
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct PointNative
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public PointNative ptReserved;
        public PointNative ptMaxSize;
        public PointNative ptMaxPosition;
        public PointNative ptMinTrackSize;
        public PointNative ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectNative
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public int cbSize;
        public RectNative rcMonitor;
        public RectNative rcWork;
        public int dwFlags;
    }
}
