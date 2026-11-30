using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using OpenTaskbar.Services;

namespace OpenTaskbar.Views;

/// <summary>
/// A small, live dock drawn from the active theme tokens, shown at the top of the theme editor. Brushes, radii and
/// indicator sizes follow through DynamicResource; the code-applied size tokens (padding, insets, hover scale, tray
/// spacing) are re-read whenever a widget pack is applied. <see cref="Highlight"/> outlines the part a token affects
/// (see <see cref="ThemePreviewRegions"/>), so hovering a field in the editor shows where it lands.
/// </summary>
public sealed class ThemeDockPreview : Border
{
    private const double IconSize = 30;
    private const double PreviewMaxInset = 64;

    private readonly Dictionary<string, List<FrameworkElement>> _regions = new(StringComparer.Ordinal);
    private readonly Canvas _overlay = new() { IsHitTestVisible = false };
    private readonly Border _screen = new();
    private readonly Border _frame = new();
    private readonly StackPanel _strip = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _paddingStart = new();
    private readonly Border _paddingEnd = new();
    private readonly ScaleTransform _hoverScale = new(1, 1);
    private readonly StackPanel _tray = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _caption = new() { FontSize = 11.5, Margin = new Thickness(2, 6, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
    private string? _highlightedToken;

    public ThemeDockPreview()
    {
        SetResourceReference(BackgroundProperty, "SettingsBackground");
        Padding = new Thickness(0, 4, 0, 8);
        _caption.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");

        _screen.CornerRadius = new CornerRadius(10);
        _screen.Height = 104;
        _screen.ClipToBounds = true;
        _screen.SetResourceReference(BackgroundProperty, "SettingsControl");
        _screen.SetResourceReference(BorderBrushProperty, "StrokeSubtle");
        _screen.BorderThickness = new Thickness(1);

        _frame.VerticalAlignment = VerticalAlignment.Bottom;
        _frame.BorderThickness = new Thickness(1);
        _frame.SetResourceReference(BackgroundProperty, "DockMaterial");
        _frame.SetResourceReference(BorderBrushProperty, "DockBorderMaterial");
        _frame.SetResourceReference(CornerRadiusProperty, "DockRadius");
        _frame.Child = BuildStrip();
        _screen.Child = _frame;
        Register(ThemePreviewRegions.Frame, _frame);

        var stage = new Grid();
        stage.Children.Add(_screen);
        stage.Children.Add(_overlay);
        var root = new StackPanel();
        root.Children.Add(stage);
        root.Children.Add(_caption);
        Child = root;

        Loaded += (_, _) =>
        {
            ThemePacks.WidgetsApplied += ThemePacks_WidgetsApplied;
            RefreshMetrics();
        };
        Unloaded += (_, _) => ThemePacks.WidgetsApplied -= ThemePacks_WidgetsApplied;
        // Redraw on size changes only: redrawing from LayoutUpdated would itself trigger layout and never stop.
        SizeChanged += (_, _) => { if (_highlightedToken is not null) DrawHighlight(); };
        ShowCaption(null);
    }

    /// <summary>Outlines the part of the preview <paramref name="token"/> affects; null clears the outline.</summary>
    public void Highlight(string? token)
    {
        _highlightedToken = ThemePreviewRegions.RegionFor(token) is null ? null : token;
        ShowCaption(token);
        DrawHighlight();
    }

    private void ShowCaption(string? token)
    {
        var region = ThemePreviewRegions.RegionFor(token);
        _caption.Text = token is null
            ? UiText.Get("ThemePreviewHint")
            : region is null ? UiText.Format("ThemePreviewNotShown", token) : token;
    }

    private void ThemePacks_WidgetsApplied(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(RefreshMetrics));

    /// <summary>Re-reads the size tokens the dock applies in code.</summary>
    private void RefreshMetrics()
    {
        object? Lookup(string key) => TryFindResource(key);
        var padStart = DockStyleTokens.Read(DockStyleTokens.ContentPaddingStart, Lookup);
        var padEnd = DockStyleTokens.Read(DockStyleTokens.ContentPaddingEnd, Lookup);
        _paddingStart.Width = padStart;
        _paddingEnd.Width = padEnd;
        var insetLeft = Math.Min(PreviewMaxInset, DockStyleTokens.Read(DockStyleTokens.SideInsetLeft, Lookup));
        var insetRight = Math.Min(PreviewMaxInset, DockStyleTokens.Read(DockStyleTokens.SideInsetRight, Lookup));
        _frame.Margin = new Thickness(insetLeft, 0, insetRight, 6);
        var scale = DockStyleTokens.Read(DockStyleTokens.HoverScale, Lookup);
        _hoverScale.ScaleX = _hoverScale.ScaleY = scale;
        var spacing = DockStyleTokens.Read(DockStyleTokens.PinnedTrayIconSpacing, Lookup);
        foreach (var icon in _tray.Children.OfType<FrameworkElement>().Where(child => child.Tag as string == "tray-icon"))
            icon.Margin = new Thickness(spacing, 0, spacing, 0);
        if (_highlightedToken is not null)
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(DrawHighlight));
    }

    private UIElement BuildStrip()
    {
        _strip.Children.Add(_paddingStart);
        Register(ThemePreviewRegions.Padding, _paddingStart);

        // Start button.
        var start = new Border { Width = IconSize + 6, Height = IconSize + 6, Margin = new Thickness(0, 4, 2, 4) };
        start.SetResourceReference(CornerRadiusProperty, "ControlRadius");
        start.SetResourceReference(BackgroundProperty, "StartTileBackground");
        var logo = new Path
        {
            Data = Geometry.Parse("M0,0 H10 V10 H0 Z M12,0 H22 V10 H12 Z M0,12 H10 V22 H0 Z M12,12 H22 V22 H12 Z"),
            Stretch = Stretch.Uniform,
            Width = IconSize * 0.6,
            Height = IconSize * 0.6
        };
        logo.SetResourceReference(Shape.FillProperty, "WindowsLogoBrush");
        start.Child = logo;
        _strip.Children.Add(start);
        Register(ThemePreviewRegions.Start, start);

        // A shell button (Search) on its hover plate.
        var shell = new Border { Width = IconSize + 6, Height = IconSize + 6, Margin = new Thickness(2, 4, 2, 4) };
        shell.SetResourceReference(CornerRadiusProperty, "ControlRadius");
        shell.SetResourceReference(BackgroundProperty, "ShellButtonHover");
        var glyph = new ContentControl { Width = 16, Height = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        glyph.SetResourceReference(StyleProperty, "WidgetIcon");
        glyph.SetResourceReference(ContentControl.ContentProperty, "IconSearch");
        glyph.SetResourceReference(Control.ForegroundProperty, "IconForeground");
        shell.Child = glyph;
        _strip.Children.Add(shell);
        Register(ThemePreviewRegions.ShellButton, shell);

        // App icons: running, foreground (hovered and magnified) and idle.
        _strip.Children.Add(AppIcon(Color.FromRgb(0x3B, 0x82, 0xF6), Color.FromRgb(0x1D, 0x4E, 0xD8), indicator: "Running", hovered: false));
        _strip.Children.Add(AppIcon(Color.FromRgb(0xF9, 0x73, 0x16), Color.FromRgb(0xC2, 0x41, 0x0C), indicator: "Active", hovered: true));
        _strip.Children.Add(AppIcon(Color.FromRgb(0x22, 0xC5, 0x5E), Color.FromRgb(0x15, 0x80, 0x3D), indicator: null, hovered: false));

        // A flexible gap, then a widget card.
        _strip.Children.Add(new Border { Width = 28 });
        var widget = new Border { Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(2, 6, 2, 6), VerticalAlignment = VerticalAlignment.Center };
        widget.SetResourceReference(BackgroundProperty, "WidgetCard");
        widget.SetResourceReference(BorderBrushProperty, "WidgetCardStroke");
        widget.BorderThickness = new Thickness(1);
        widget.SetResourceReference(CornerRadiusProperty, "WidgetRadius");
        var texts = new StackPanel();
        var value = new TextBlock { Text = "12:34", FontSize = 13, FontWeight = FontWeights.SemiBold };
        value.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        value.SetResourceReference(TextBlock.FontFamilyProperty, "InterfaceFont");
        var label = new TextBlock { Text = DateTime.Today.ToString("ddd", UiText.Current.Language.Culture), FontSize = 10 };
        label.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        label.SetResourceReference(TextBlock.FontFamilyProperty, "InterfaceFont");
        texts.Children.Add(value);
        texts.Children.Add(label);
        widget.Child = texts;
        _strip.Children.Add(widget);
        Register(ThemePreviewRegions.Widget, widget);
        Register(ThemePreviewRegions.Text, texts);

        // Pinned tray icons and the background-apps chevron.
        foreach (var color in new[] { Color.FromRgb(0x94, 0xA3, 0xB8), Color.FromRgb(0xA7, 0x8B, 0xFA), Color.FromRgb(0xF4, 0x72, 0xB6) })
            _tray.Children.Add(new Ellipse { Width = 12, Height = 12, Fill = new SolidColorBrush(color), Tag = "tray-icon" });
        var chevron = new ContentControl { Width = 14, Height = 14, Margin = new Thickness(4, 0, 0, 0) };
        chevron.SetResourceReference(StyleProperty, "WidgetIcon");
        chevron.SetResourceReference(ContentControl.ContentProperty, "IconChevronUp");
        chevron.SetResourceReference(Control.ForegroundProperty, "IconForeground");
        _tray.Children.Add(chevron);
        _tray.Margin = new Thickness(4, 0, 2, 0);
        _strip.Children.Add(_tray);
        Register(ThemePreviewRegions.Tray, _tray);

        _strip.Children.Add(_paddingEnd);
        Register(ThemePreviewRegions.Padding, _paddingEnd);
        return _strip;
    }

    private FrameworkElement AppIcon(Color top, Color bottom, string? indicator, bool hovered)
    {
        var cell = new Grid { Width = IconSize + 10, Height = IconSize + 14, Margin = new Thickness(1, 0, 1, 0) };
        if (hovered)
        {
            var plate = new Border();
            plate.SetResourceReference(BackgroundProperty, "DockButtonHover");
            plate.SetResourceReference(CornerRadiusProperty, "ControlRadius");
            cell.Children.Add(plate);
            Register(ThemePreviewRegions.Hover, cell);
        }

        var icon = new Border
        {
            Width = IconSize,
            Height = IconSize,
            CornerRadius = new CornerRadius(IconSize * 0.24),
            Background = new LinearGradientBrush(top, bottom, 90),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 4),
            RenderTransformOrigin = new Point(0.5, 1)
        };
        if (hovered) icon.RenderTransform = _hoverScale;
        cell.Children.Add(icon);
        Register(ThemePreviewRegions.AppIcon, icon);

        if (indicator is not null)
        {
            var dot = new Rectangle { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 1) };
            dot.SetResourceReference(Shape.FillProperty, "AccentBrush");
            dot.SetResourceReference(WidthProperty, $"DockIndicator{indicator}Width");
            dot.SetResourceReference(HeightProperty, $"DockIndicator{indicator}Height");
            dot.SetResourceReference(Rectangle.RadiusXProperty, $"DockIndicator{indicator}Radius");
            dot.SetResourceReference(Rectangle.RadiusYProperty, $"DockIndicator{indicator}Radius");
            dot.SetResourceReference(OpacityProperty, $"DockIndicator{indicator}Opacity");
            cell.Children.Add(dot);
            Register(ThemePreviewRegions.Indicator, dot);
        }
        return cell;
    }

    private void Register(string region, FrameworkElement element)
    {
        if (!_regions.TryGetValue(region, out var list)) _regions[region] = list = [];
        list.Add(element);
    }

    private void DrawHighlight()
    {
        _overlay.Children.Clear();
        var region = ThemePreviewRegions.RegionFor(_highlightedToken);
        if (region is null || !IsLoaded) return;

        IEnumerable<Rect> rects = region == ThemePreviewRegions.Insets
            ? InsetRects()
            : (_regions.TryGetValue(region, out var elements) ? elements : []).Select(BoundsOf).Where(rect => !rect.IsEmpty);
        foreach (var rect in rects)
        {
            var outline = new Rectangle
            {
                Width = Math.Max(4, rect.Width + 4),
                Height = Math.Max(4, rect.Height + 4),
                StrokeThickness = 1.5,
                StrokeDashArray = [3, 2],
                RadiusX = 4,
                RadiusY = 4
            };
            outline.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
            var fill = new SolidColorBrush(Color.FromArgb(0x26, 0x38, 0xBD, 0xF8));
            outline.Fill = fill;
            Canvas.SetLeft(outline, rect.X - 2);
            Canvas.SetTop(outline, rect.Y - 2);
            _overlay.Children.Add(outline);
        }
    }

    private Rect BoundsOf(FrameworkElement element)
    {
        if (!element.IsVisible || element.ActualWidth <= 0 && element.ActualHeight <= 0) return Rect.Empty;
        try
        {
            return element.TransformToVisual(_overlay).TransformBounds(new Rect(element.RenderSize));
        }
        catch (InvalidOperationException)
        {
            return Rect.Empty;
        }
    }

    /// <summary>The two strips between the preview screen's edges and the dock frame.</summary>
    private IEnumerable<Rect> InsetRects()
    {
        var frame = BoundsOf(_frame);
        var screen = BoundsOf(_screen);
        if (frame.IsEmpty || screen.IsEmpty) yield break;
        if (frame.Left - screen.Left > 1) yield return new Rect(screen.Left + 2, frame.Top, frame.Left - screen.Left - 4, frame.Height);
        if (screen.Right - frame.Right > 1) yield return new Rect(frame.Right + 2, frame.Top, screen.Right - frame.Right - 4, frame.Height);
    }
}
