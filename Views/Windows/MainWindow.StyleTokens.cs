using OpenTaskbar.Services;

namespace OpenTaskbar;

/// <summary>
/// Theme-pack style tokens that the dock applies in code. Values come from the resource tree (a widget pack writes
/// them before the dock is built) and are clamped by <see cref="DockStyleTokens"/>.
/// </summary>
public partial class MainWindow
{
    /// <summary>Reads one numeric style token from the resource tree, falling back to its built-in default.</summary>
    private double ReadStyleToken(DockStyleTokens.Token token) =>
        DockStyleTokens.Read(token, key => TryFindResource(key));

    /// <summary>Inner padding before the first and after the last dock item, along the dock axis.</summary>
    private (double Start, double End) DockContentPadding =>
        (ReadStyleToken(DockStyleTokens.ContentPaddingStart), ReadStyleToken(DockStyleTokens.ContentPaddingEnd));

    /// <summary>
    /// Outer gaps between the dock surface and the screen edges along the dock axis. Edge-to-edge (Fill) mode is
    /// always flush; full-width and floating docks use their own token pairs.
    /// </summary>
    private (double Start, double End) DockSideInsets => IsEdgeToEdge
        ? (0, 0)
        : IsFullWidth
            ? (ReadStyleToken(DockStyleTokens.FullWidthSideInsetLeft), ReadStyleToken(DockStyleTokens.FullWidthSideInsetRight))
            : (ReadStyleToken(DockStyleTokens.SideInsetLeft), ReadStyleToken(DockStyleTokens.SideInsetRight));

    /// <summary>Peak fisheye scale from the DockHoverScale token (1.0 to 2.0, default 1.5).</summary>
    private double MagnificationPeakScale => ReadStyleToken(DockStyleTokens.HoverScale);

    private double[]? _appliedStyleTokens;

    /// <summary>Current values of every code-applied style token, in <see cref="DockStyleTokens.All"/> order.</summary>
    private double[] CaptureStyleTokens() => DockStyleTokens.All.Select(ReadStyleToken).ToArray();

    /// <summary>Records the token values the dock was laid out with, so later theme applies can detect changes.</summary>
    private void RememberStyleTokens() => _appliedStyleTokens = CaptureStyleTokens();

    /// <summary>
    /// A widget pack was applied (theme editor save, Reload, theme switch, or any preferences save). XAML tokens
    /// follow by themselves through DynamicResource; the code-applied ones are re-laid out here, but only when one
    /// of them actually changed, so ordinary preference saves (a drag-and-drop reorder, say) cost nothing.
    /// </summary>
    private void ThemePacks_WidgetsApplied(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(ApplyChangedStyleTokens));

    private void ApplyChangedStyleTokens()
    {
        if (_closed || !IsLoaded) return;
        var current = CaptureStyleTokens();
        if (_appliedStyleTokens is { } applied && applied.SequenceEqual(current)) return;
        _appliedStyleTokens = current;

        ResetMagnification(immediate: true);
        ApplyIndicatorMargin(Edge);
        PinnedTrayStrip.RefreshItemSpacing();
        ApplySizeProfile();
        ApplyDockMargin();
        ResizeDockToContent();
    }
}
