using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace Reyvu.UI;

public enum BackdropStyle
{
    Acrylic,
    Mica,
    Solid
}

/// <summary>
/// Manages Windows 11 DWM Liquid Glass (Acrylic / Mica), immersive dark frame,
/// native rounded corners, and custom WPF WindowChrome while keeping AllowsTransparency=False
/// for 100% LibVLC VideoView HWND airspace compatibility.
/// </summary>
public static class WindowBackdrop
{
    const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    const int DWMWA_BORDER_COLOR = 34;
    const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

    const int DWMWCP_DONOTROUND = 1;
    const int DWMWCP_ROUND = 2;

    const int DWMSBT_NONE = 1;
    const int DWMSBT_MAINWINDOW = 2;      // Mica
    const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic (Liquid Glass)

    const int GWL_STYLE = -16;
    const int WS_SYSMENU = 0x00080000;
    const uint SWP_NOSIZE = 0x0001;
    const uint SWP_NOMOVE = 0x0002;
    const uint SWP_NOZORDER = 0x0004;
    const uint SWP_NOACTIVATE = 0x0010;
    const uint SWP_FRAMECHANGED = 0x0020;
    const uint SWP_NOOWNERZORDER = 0x0200;

    public static bool SupportsSystemBackdrop => Environment.OSVersion.Version.Build >= 22621;
    public static bool SupportsRoundedCorners => Environment.OSVersion.Version.Build >= 22000;

    public static BackdropStyle Parse(string? raw) => raw?.Trim().ToLowerInvariant() switch
    {
        "mica" => BackdropStyle.Mica,
        "solid" => BackdropStyle.Solid,
        _ => BackdropStyle.Acrylic
    };

    public static string Serialize(BackdropStyle style) => style switch
    {
        BackdropStyle.Mica => "mica",
        BackdropStyle.Solid => "solid",
        _ => "acrylic"
    };

    public static void AttachChrome(Window window, double captionHeight = 48, bool resizable = true)
    {
        WindowChrome.SetWindowChrome(window, new WindowChrome
        {
            CaptionHeight = captionHeight,
            ResizeBorderThickness = resizable ? new Thickness(6) : new Thickness(0),
            GlassFrameThickness = new Thickness(-1),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });
        StripNativeCaptionButtons(window);
    }

    public static void StripNativeCaptionButtons(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        StripNativeCaptionButtons(hwnd);
    }

    public static void StripNativeCaptionButtons(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        int style = GetWindowLong(hwnd, GWL_STYLE);
        if ((style & WS_SYSMENU) == 0) return;
        SetWindowLong(hwnd, GWL_STYLE, style & ~WS_SYSMENU);
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
    }

    internal static bool HasNativeSysMenu(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        return hwnd != IntPtr.Zero && (GetWindowLong(hwnd, GWL_STYLE) & WS_SYSMENU) != 0;
    }

    public static void Apply(Window window, BackdropStyle style, Border? tintLayer = null, bool roundedCorners = true)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        bool useLiveBackdrop = SupportsSystemBackdrop && style != BackdropStyle.Solid;

        if (useLiveBackdrop)
        {
            window.Background = Brushes.Transparent;
            if (tintLayer != null)
            {
                tintLayer.Background = style == BackdropStyle.Acrylic
                    ? Theme.Paint("#AD0A0D15")
                    : Theme.Paint("#C20C1018");
            }
        }
        else
        {
            window.Background = Theme.Paint("#0C0F15");
            if (tintLayer != null)
                tintLayer.Background = Theme.Paint("#F60C0F15");
        }

        if (hwnd == IntPtr.Zero) return;

        try
        {
            int dark = 1;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

            if (SupportsRoundedCorners)
            {
                int corner = roundedCorners ? DWMWCP_ROUND : DWMWCP_DONOTROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

                // Subtle glass border tint (COLORREF 0x00BBGGRR)
                int borderColor = roundedCorners ? 0x003D332B : 0x00000000;
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
            }

            if (SupportsSystemBackdrop)
            {
                if (HwndSource.FromHwnd(hwnd)?.CompositionTarget is { } ct)
                    ct.BackgroundColor = useLiveBackdrop ? Colors.Transparent : Color.FromRgb(0x0C, 0x0F, 0x15);

                int backdrop = style switch
                {
                    BackdropStyle.Acrylic => DWMSBT_TRANSIENTWINDOW,
                    BackdropStyle.Mica => DWMSBT_MAINWINDOW,
                    _ => DWMSBT_NONE
                };
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
            }

            if (WindowChrome.GetWindowChrome(window) != null)
            {
                StripNativeCaptionButtons(hwnd);
                _ = window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
                {
                    if (WindowChrome.GetWindowChrome(window) != null)
                        StripNativeCaptionButtons(window);
                });
            }
        }
        catch { }
    }

    public static void SetFullscreenChrome(Window window, bool fullscreen, BackdropStyle style, Border? tintLayer = null, double captionHeight = 48)
    {
        if (fullscreen)
        {
            WindowChrome.SetWindowChrome(window, null);
            Apply(window, BackdropStyle.Solid, tintLayer, roundedCorners: false);
            window.Background = Brushes.Black;
            if (tintLayer != null) tintLayer.Background = Brushes.Black;
        }
        else
        {
            AttachChrome(window, captionHeight, resizable: true);
            Apply(window, style, tintLayer, roundedCorners: true);
        }
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

    [DllImport("user32.dll", SetLastError = true)]
    static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
}
