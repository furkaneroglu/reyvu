using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Reyvu.UI;

internal sealed class NativeVideoHwndHost : HwndHost
{
    const int WS_CHILD = 0x40000000;
    const int WS_VISIBLE = 0x10000000;
    const int WS_CLIPCHILDREN = 0x02000000;
    const int WS_CLIPSIBLINGS = 0x04000000;
    const int WM_ERASEBKGND = 0x0014;

    IntPtr _hwnd;
    IntPtr _blackBrush;

    public IntPtr VideoHwnd => _hwnd;

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        _blackBrush = CreateSolidBrush(0x00000000);
        _hwnd = CreateWindowEx(
            0,
            "STATIC",
            "",
            WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN | WS_CLIPSIBLINGS,
            0, 0,
            Math.Max(1, (int)ActualWidth),
            Math.Max(1, (int)ActualHeight),
            hwndParent.Handle,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);
        return new HandleRef(this, _hwnd);
    }

    protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_ERASEBKGND && _blackBrush != IntPtr.Zero)
        {
            if (GetClientRect(hwnd, out var rc))
                FillRect(wParam, ref rc, _blackBrush);
            handled = true;
            return new IntPtr(1);
        }
        return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        if (hwnd.Handle != IntPtr.Zero)
            DestroyWindow(hwnd.Handle);
        _hwnd = IntPtr.Zero;
        if (_blackBrush != IntPtr.Zero)
        {
            DeleteObject(_blackBrush);
            _blackBrush = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowEx(
        int dwExStyle, string lpClassName, string lpWindowName, int dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    static extern int FillRect(IntPtr hDC, ref RECT lprc, IntPtr hbr);

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateSolidBrush(int crColor);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr hObject);
}

public sealed class MpvVideoHost : Grid, IDisposable
{
    readonly NativeVideoHwndHost _host;
    Window? _overlayWindow;
    Window? _ownerWindow;
    UIElement? _overlayContent;
    bool _disposed;

    public MpvVideoHost()
    {
        Background = Brushes.Black;
        ClipToBounds = true;
        _host = new NativeVideoHwndHost();
        Children.Add(_host);
        Loaded += (_, _) => HookOwner();
        Unloaded += (_, _) => CloseOverlayWindow();
        SizeChanged += (_, _) => SyncOverlayBounds();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) HideOverlay();
            else SyncOverlayBounds();
        };
    }

    public IntPtr VideoHwnd => _host.VideoHwnd;

    public IntPtr EnsureVideoHwnd()
    {
        if (_host.VideoHwnd == IntPtr.Zero)
        {
            Visibility = Visibility.Visible;
            UpdateLayout();
        }
        return _host.VideoHwnd;
    }

    public UIElement? OverlayContent
    {
        get => _overlayContent;
        set
        {
            if (ReferenceEquals(_overlayContent, value)) return;
            _overlayContent = value;
            if (value == null)
            {
                CloseOverlayWindow();
            }
            else
            {
                EnsureOverlayWindow(value);
                SyncOverlayBounds();
            }
        }
    }

    void HookOwner()
    {
        var owner = Window.GetWindow(this);
        if (ReferenceEquals(owner, _ownerWindow)) return;
        if (_ownerWindow != null)
        {
            _ownerWindow.LocationChanged -= OwnerBoundsChanged;
            _ownerWindow.SizeChanged -= OwnerBoundsChanged;
            _ownerWindow.StateChanged -= OwnerBoundsChanged;
        }
        _ownerWindow = owner;
        if (_ownerWindow != null)
        {
            _ownerWindow.LocationChanged += OwnerBoundsChanged;
            _ownerWindow.SizeChanged += OwnerBoundsChanged;
            _ownerWindow.StateChanged += OwnerBoundsChanged;
        }
    }

    void OwnerBoundsChanged(object? sender, EventArgs e) => SyncOverlayBounds();

    void EnsureOverlayWindow(UIElement content)
    {
        HookOwner();
        if (_overlayWindow == null)
        {
            _overlayWindow = new Window
            {
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                ShowActivated = false,
                Owner = _ownerWindow,
                Content = content
            };
            SyncOverlayBounds();
            _overlayWindow.Show();
        }
        else
        {
            _overlayWindow.Content = content;
            if (!_overlayWindow.IsVisible) _overlayWindow.Show();
        }
    }

    void HideOverlay()
    {
        if (_overlayWindow != null && _overlayWindow.IsVisible)
            _overlayWindow.Hide();
    }

    void SyncOverlayBounds()
    {
        if (_overlayWindow == null || !IsVisible || ActualWidth <= 0 || ActualHeight <= 0) return;
        var src = PresentationSource.FromVisual(this);
        if (src?.CompositionTarget == null) return;
        try
        {
            var topLeftPx = PointToScreen(new Point(0, 0));
            var bottomRightPx = PointToScreen(new Point(ActualWidth, ActualHeight));
            var m = src.CompositionTarget.TransformFromDevice;
            var tl = m.Transform(topLeftPx);
            var br = m.Transform(bottomRightPx);
            _overlayWindow.Left = tl.X;
            _overlayWindow.Top = tl.Y;
            _overlayWindow.Width = Math.Max(1, br.X - tl.X);
            _overlayWindow.Height = Math.Max(1, br.Y - tl.Y);
            if (!_overlayWindow.IsVisible) _overlayWindow.Show();
        }
        catch { }
    }

    void CloseOverlayWindow(bool immediate = false)
    {
        if (_overlayWindow == null) return;
        var w = _overlayWindow;
        _overlayWindow = null;
        try { w.IsHitTestVisible = false; } catch { }
        try { w.Hide(); } catch { }
        try { w.Content = null; } catch { }
        if (immediate || _disposed || Dispatcher.HasShutdownStarted)
        {
            try { w.Close(); } catch { }
        }
        else
        {
            // Defer native HWND teardown so WPF PopupControlService finishes any active mouse-move hit test cleanly.
            _ = Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
            {
                try { w.Close(); } catch { }
            });
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _overlayContent = null;
        CloseOverlayWindow(immediate: true);
        if (_ownerWindow != null)
        {
            _ownerWindow.LocationChanged -= OwnerBoundsChanged;
            _ownerWindow.SizeChanged -= OwnerBoundsChanged;
            _ownerWindow.StateChanged -= OwnerBoundsChanged;
            _ownerWindow = null;
        }
        try { _host.Dispose(); } catch { }
    }
}
