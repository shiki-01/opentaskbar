using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace OpenTaskbar.Views;

/// <summary>
/// Invisible flexible gap in the dock strip. On a full-width dock it absorbs the free length so the items after it
/// are pushed to the far end; everywhere else (content-sized dock, overflowing strip) its length is zero. The
/// length is owned by <c>MainWindow</c>, which computes it with <see cref="Services.DockFlexSpacerLayout"/>.
/// </summary>
public sealed class DockFlexSpacer : Border
{
    private static readonly Brush HitTestBrush = CreateHitTestBrush();

    public DockFlexSpacer(string token)
    {
        Token = token;
        Tag = token;
        Focusable = false;
        Background = HitTestBrush;
        BorderThickness = new Thickness(1);
        BorderBrush = Brushes.Transparent;
        CornerRadius = new CornerRadius(8);
        Margin = new Thickness(0);
        Width = 0;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        SnapsToDevicePixels = true;
        System.Windows.Automation.AutomationProperties.SetName(this, Token);
    }

    /// <summary>The <c>spacer:&lt;id&gt;</c> order token this element represents.</summary>
    public string Token { get; }

    /// <summary>
    /// Fixed length along the dock axis, or null for a flexible spacer. A fixed spacer keeps this length in every
    /// layout mode and never gives length back to magnification.
    /// </summary>
    public double? FixedLength { get; set; }

    /// <summary>Whether this spacer absorbs free length (true) or keeps <see cref="FixedLength"/> (false).</summary>
    public bool IsFlexible => FixedLength is null;

    /// <summary>
    /// Whether hovering shows the faint outline. Off while dock items are locked, since the outline only exists to
    /// help find a spacer to drag.
    /// </summary>
    public bool ShowsHoverOutline
    {
        get => _showsHoverOutline;
        set
        {
            _showsHoverOutline = value;
            if (!value) ClearHoverOutline();
        }
    }

    private bool _showsHoverOutline = true;

    /// <summary>Resting length along the dock axis, before magnification takes any of it back.</summary>
    public double RestLength { get; private set; }

    /// <summary>Whether the dock is vertical; decides whether the length is applied to Width or Height.</summary>
    public bool IsVerticalAxis { get; private set; }

    /// <summary>Length currently applied along the dock axis.</summary>
    public double CurrentLength => IsVerticalAxis
        ? (double.IsNaN(Height) ? 0 : Height)
        : (double.IsNaN(Width) ? 0 : Width);

    /// <summary>Sets the resting length and the axis it applies to.</summary>
    public void SetRestLength(double length, bool vertical)
    {
        RestLength = double.IsFinite(length) && length > 0 ? length : 0;
        IsVerticalAxis = vertical;
        ApplyLength(RestLength);
    }

    /// <summary>Applies a temporary length (magnification) without changing <see cref="RestLength"/>.</summary>
    public void ApplyLength(double length)
    {
        var value = double.IsFinite(length) && length > 0 ? length : 0;
        if (IsVerticalAxis)
        {
            if (!double.IsNaN(Width)) Width = double.NaN;
            if (Height != value) Height = value;
        }
        else
        {
            if (!double.IsNaN(Height)) Height = double.NaN;
            if (Width != value) Width = value;
        }
    }

    /// <summary>Restores the resting length after magnification ends.</summary>
    public void RestoreRestLength() => ApplyLength(RestLength);

    protected override void OnMouseEnter(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        if (!ShowsHoverOutline) return;
        // A faint outline shows where the gap is, so it can be found, dragged and removed.
        SetResourceReference(BorderBrushProperty, "TextSecondary");
        Opacity = 0.35;
    }

    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        ClearHoverOutline();
    }

    private void ClearHoverOutline()
    {
        BorderBrush = Brushes.Transparent;
        Opacity = 1.0;
    }

    private static Brush CreateHitTestBrush()
    {
        // Fully transparent brushes still hit-test, unlike a null background.
        var brush = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
        brush.Freeze();
        return brush;
    }
}
