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
}
