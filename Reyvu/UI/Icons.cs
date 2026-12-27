using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ShapePath = System.Windows.Shapes.Path;

namespace Reyvu.UI;

public enum IconKind
{
    Home,
    LiveTv,
    Film,
    Clapperboard,
    Bookmark,
    BookmarkFilled,
    History,
    Keyboard,
    Globe,
    Plus,
    Play,
    PlayFilled,
    Pause,
    Replay,
    SkipBack10,
    SkipForward10,
    VolumeHigh,
    VolumeLow,
    VolumeMute,
    AudioTracks,
    Subtitles,
    Maximize,
    Minimize,
    Refresh,
    Close,
    ChevronLeft,
    ChevronRight,
    ChevronUp,
    ChevronDown,
    Info,
    Layers,
    Star,
    StarFilled,
    Check,
    Search,
    Filter,
    Sort,
    Calendar,
    Radio,
    Folder,
    Link,
    Server,
    Trash,
    Alert,
    Clock,
    Sparkles,
    WindowMinimize,
    WindowMaximize,
    WindowRestore,
    PanelLeftClose,
    PanelLeftOpen,
    Sliders,
    Palette,
    CheckCircle,
    AspectRatio,
    Gauge,
    Moon,
    HistoryBack,
    Heart,
    HeartFilled,
    GridView,
    Layers3D,
    Signal,
    CheckBadge,
    Pin,
    PictureInPicture,
    Activity
}

/// <summary>
/// Font-independent Lucide-style vector icon library (24x24 viewBox, frozen StreamGeometries).
/// </summary>
public static class Icons
{
    static readonly Dictionary<IconKind, Geometry> Cache = new();
    static readonly object CacheLock = new();

    static string PathData(IconKind kind) => kind switch
    {
        IconKind.Home =>
            "M3 10.5L12 3l9 7.5V20a1.5 1.5 0 0 1-1.5 1.5H15v-6.5H9v6.5H4.5A1.5 1.5 0 0 1 3 20z",
        IconKind.LiveTv =>
            "M4 7h16a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V9a2 2 0 0 1 2-2z M8 3l4 4 4-4",
        IconKind.Film =>
            "M4 3h16a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1z M7 3v18 M17 3v18 M3 8h4 M17 8h4 M3 12h18 M3 16h4 M17 16h4",
        IconKind.Clapperboard =>
            "M3 11h18v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1v-9z M3 11l1.8-6.4A1 1 0 0 1 5.76 4l13.6-1a1 1 0 0 1 1.07.9L21 11 M8 4l2.5 7 M14 3.5l2.5 7.5",
        IconKind.Bookmark or IconKind.BookmarkFilled =>
            "M6 3h12a1 1 0 0 1 1 1v17l-7-4-7 4V4a1 1 0 0 1 1-1z",
        IconKind.History =>
            "M3 12a9 9 0 1 0 3-6.7L3 8 M3 3v5h5 M12 7v5l3.5 2",
        IconKind.Keyboard =>
            "M3 6h18a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2z M6 10h.01 M10 10h.01 M14 10h.01 M18 10h.01 M7 14h10",
        IconKind.Globe =>
            "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20z M2 12h20 M12 2a15 15 0 0 1 0 20 M12 2a15 15 0 0 0 0 20",
        IconKind.Plus =>
            "M12 5v14 M5 12h14",
        IconKind.Play or IconKind.PlayFilled =>
            "M6 4.5l13 7.5-13 7.5z",
        IconKind.Pause =>
            "M7 4h3.5v16H7z M13.5 4H17v16h-3.5z",
        IconKind.Replay =>
            "M4 12a8 8 0 1 0 2.34-5.66L4 8.5 M4 4v4.5h4.5",
        IconKind.SkipBack10 =>
            "M11 4L6 8l5 4 M6 8h8a6 6 0 1 1-5.65 8",
        IconKind.SkipForward10 =>
            "M13 4l5 4-5 4 M18 8h-8a6 6 0 1 0 5.65 8",
        IconKind.VolumeHigh =>
            "M11 5L6 9H3v6h3l5 4V5z M15.5 8.5a5 5 0 0 1 0 7 M18.5 5.5a9 9 0 0 1 0 13",
        IconKind.VolumeLow =>
            "M11 5L6 9H3v6h3l5 4V5z M15.5 8.5a5 5 0 0 1 0 7",
        IconKind.VolumeMute =>
            "M11 5L6 9H3v6h3l5 4V5z M21 9l-6 6 M15 9l6 6",
        IconKind.AudioTracks =>
            "M9 18V5l12-2v13 M9 18a3 3 0 1 1-6 0 3 3 0 0 1 6 0z M21 16a3 3 0 1 1-6 0 3 3 0 0 1 6 0z",
        IconKind.Subtitles =>
            "M3 5h18a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1z M6 11h5 M13 11h5 M6 15h8 M16 15h2",
        IconKind.Maximize =>
            "M8 3H5a2 2 0 0 0-2 2v3 M16 3h3a2 2 0 0 1 2 2v3 M8 21H5a2 2 0 0 1-2-2v-3 M16 21h3a2 2 0 0 0 2-2v-3",
        IconKind.Minimize =>
            "M4 14h4v4 M20 14h-4v4 M4 10h4V6 M20 10h-4V6",
        IconKind.Refresh =>
            "M21 12a9 9 0 1 1-2.64-6.36L21 8 M21 3v5h-5",
        IconKind.Close =>
            "M18 6L6 18 M6 6l12 12",
        IconKind.ChevronLeft =>
            "M15 18l-6-6 6-6",
        IconKind.ChevronRight =>
            "M9 18l6-6-6-6",
        IconKind.ChevronUp =>
            "M18 15l-6-6-6 6",
        IconKind.ChevronDown =>
            "M6 9l6 6 6-6",
        IconKind.Info =>
            "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20z M12 16v-4 M12 8h.01",
        IconKind.Layers =>
            "M12 2L2 7l10 5 10-5-10-5z M2 12l10 5 10-5 M2 17l10 5 10-5",
        IconKind.Star or IconKind.StarFilled =>
            "M12 2.5l2.9 5.9 6.6.9-4.75 4.6 1.12 6.55L12 17.3l-5.87 3.15 1.12-6.55L2.5 9.3l6.6-.9z",
        IconKind.Check =>
            "M20 6L9 17l-5-5",
        IconKind.Search =>
            "M11 3a8 8 0 1 0 0 16 8 8 0 0 0 0-16z M21 21l-4.35-4.35",
        IconKind.Filter =>
            "M3 5h18 M6 12h12 M10 19h4",
        IconKind.Sort =>
            "M7 4v16 M3 8l4-4 4 4 M17 20V4 M13 16l4 4 4-4",
        IconKind.Calendar =>
            "M3 6h18a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2z M16 2v4 M8 2v4 M1 10h22",
        IconKind.Radio =>
            "M4.9 19.1C1 15.2 1 8.8 4.9 4.9 M7.8 16.2c-2.3-2.3-2.3-6.1 0-8.5 M16.2 7.8c2.3 2.3 2.3 6.1 0 8.5 M19.1 4.9C23 8.8 23 15.2 19.1 19.1 M12 10a2 2 0 1 0 0 4 2 2 0 0 0 0-4z",
        IconKind.Folder =>
            "M3 6a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z",
        IconKind.Link =>
            "M10 13a5 5 0 0 0 7.07 0l3-3a5 5 0 0 0-7.07-7.07l-1.5 1.5 M14 11a5 5 0 0 0-7.07 0l-3 3a5 5 0 0 0 7.07 7.07l1.5-1.5",
        IconKind.Server =>
            "M3 4h18a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1z M3 14h18a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1v-4a1 1 0 0 1 1-1z M6 7h.01 M6 17h.01",
        IconKind.Trash =>
            "M3 6h18 M8 6V4a1 1 0 0 1 1-1h6a1 1 0 0 1 1 1v2 M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6 M10 11v6 M14 11v6",
        IconKind.Alert =>
            "M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z M12 9v4 M12 17h.01",
        IconKind.Clock =>
            "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20z M12 6v6l4 2",
        IconKind.Sparkles =>
            "M12 3l1.6 4.4L18 9l-4.4 1.6L12 15l-1.6-4.4L6 9l4.4-1.6z M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z M5 3l.6 1.4L7 5l-1.4.6L5 7l-.6-1.4L3 5l1.4-.6z",
        IconKind.WindowMinimize =>
            "M5 12h14",
        IconKind.WindowMaximize =>
            "M5 5h14v14H5z",
        IconKind.WindowRestore =>
            "M5 9h10v10H5z M9 9V5h10v10h-4",
        IconKind.PanelLeftClose =>
            "M4 4h16a1 1 0 0 1 1 1v14a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1z M9 4v16 M16 10l-2 2 2 2",
        IconKind.PanelLeftOpen =>
            "M4 4h16a1 1 0 0 1 1 1v14a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1z M9 4v16 M14 10l2 2-2 2",
        IconKind.Sliders =>
            "M4 6h16 M4 12h16 M4 18h16 M8 3v6 M16 9v6 M10 15v6",
        IconKind.Palette =>
            "M12 2a10 10 0 1 0 0 20h1a2 2 0 0 0 2-2 1.8 1.8 0 0 0-.5-1.3 1.7 1.7 0 0 1 1.2-2.9H18a4 4 0 0 0 4-4c0-5.4-4.5-9.8-10-9.8z M7.5 10.5h.01 M10.5 7.5h.01 M14.5 7.5h.01 M17.5 10.5h.01",
        IconKind.CheckCircle =>
            "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20z M9 12l2 2 4-4",
        IconKind.AspectRatio =>
            "M3 5h18a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2z M7 12V9h3 M17 12v3h-3",
        IconKind.Gauge =>
            "M12 14l4-4 M3.34 19a10 10 0 1 1 17.32 0",
        IconKind.Moon =>
            "M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z",
        IconKind.HistoryBack =>
            "M3 7v5h5 M3 12a9 9 0 1 0 2.64-6.36L3 8 M12 8v4l3 2",
        IconKind.Heart or IconKind.HeartFilled =>
            "M20.84 4.61a5.5 5.5 0 0 0-7.78 0L12 5.67l-1.06-1.06a5.5 5.5 0 0 0-7.78 7.78L12 21.23l8.84-8.84a5.5 5.5 0 0 0 0-7.78z",
        IconKind.GridView =>
            "M3 3h7v7H3z M14 3h7v7h-7z M14 14h7v7h-7z M3 14h7v7H3z",
        IconKind.Layers3D =>
            "M12 2l9 5-9 5-9-5 9-5z M3 7v10l9 5 9-5V7 M12 12v10",
        IconKind.Signal =>
            "M2 20h.01 M7 20v-4 M12 20v-8 M17 20V8 M22 20V4",
        IconKind.CheckBadge =>
            "M12 2l2.4 2.4h3.4v3.4L20.2 10l-1.4 3 1.4 3-2.4 2.2v3.4h-3.4L12 24l-2.4-2.4H6.2v-3.4L3.8 16l1.4-3-1.4-3 2.4-2.2V4.4h3.4z M8.5 12.2l2.3 2.3 4.7-4.8",
        IconKind.Pin =>
            "M12 17v5 M9 10.76a2 2 0 0 1-1.11 1.79l-1.78.9A2 2 0 0 0 5 15.24V16h14v-.76a2 2 0 0 0-1.11-1.79l-1.78-.9A2 2 0 0 1 15 10.76V6h1a1 1 0 0 0 0-2H8a1 1 0 0 0 0 2h1z",
        IconKind.PictureInPicture =>
            "M3 5h18a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1z M12 12h7v5h-7z",
        IconKind.Activity =>
            "M2 12h4l3-7 5 14 3-7h5",
        _ => "M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16z"
    };

    static bool IsSolidDefault(IconKind kind) =>
        kind is IconKind.PlayFilled or IconKind.BookmarkFilled or IconKind.StarFilled or IconKind.HeartFilled or IconKind.Pause;

    public static Geometry GetGeometry(IconKind kind)
    {
        lock (CacheLock)
        {
            if (Cache.TryGetValue(kind, out var g)) return g;
            var parsed = Geometry.Parse(PathData(kind));
            parsed.Freeze();
            Cache[kind] = parsed;
            return parsed;
        }
    }

    public static FrameworkElement Create(
        IconKind kind,
        double size = 16,
        Brush? brush = null,
        bool? filled = null,
        double strokeThickness = 1.85)
    {
        bool solid = filled ?? IsSolidDefault(kind);
        var path = new ShapePath
        {
            Data = GetGeometry(kind),
            Width = 24,
            Height = 24,
            Stretch = Stretch.None,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            SnapsToDevicePixels = false
        };

        var color = brush ?? Brushes.White;
        if (solid)
        {
            path.Fill = color;
            path.Stroke = Brushes.Transparent;
            path.StrokeThickness = 0;
        }
        else
        {
            path.Fill = Brushes.Transparent;
            path.Stroke = color;
            path.StrokeThickness = strokeThickness;
        }

        // Fixed 24x24 canvas guarantees exact aspect ratio and centering regardless of stroke bounds
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(path);

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = canvas,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsHitTestVisible = false
        };
    }

    public static StackPanel Label(
        IconKind kind,
        string text,
        double iconSize = 15,
        double fontSize = 13,
        Brush? iconBrush = null,
        Brush? textBrush = null,
        bool bold = true,
        bool? filled = null,
        double gap = 8)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var icon = Create(kind, iconSize, iconBrush ?? textBrush, filled);
        icon.Margin = new Thickness(0, 0, gap, 0);
        panel.Children.Add(icon);

        var tb = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (textBrush != null) tb.Foreground = textBrush;
        panel.Children.Add(tb);
        return panel;
    }

    public static (StackPanel Panel, TextBlock Text) NamedLabel(
        IconKind kind,
        string text,
        double iconSize = 15,
        double fontSize = 13,
        Brush? iconBrush = null,
        Brush? textBrush = null,
        bool bold = true,
        bool? filled = null,
        double gap = 7)
    {
        var panel = Label(kind, text, iconSize, fontSize, iconBrush, textBrush, bold, filled, gap);
        var tb = (TextBlock)panel.Children[1];
        return (panel, tb);
    }
}
