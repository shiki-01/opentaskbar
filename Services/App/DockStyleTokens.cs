namespace OpenTaskbar.Services;

/// <summary>
/// Numeric dock style tokens that code (not XAML) applies: dock padding and side insets, the running indicator
/// geometry, the magnification peak and the pinned tray spacing. Defaults live in Design/Tokens/Layout.xaml so a
/// widget pack can replace them like any other token; this class names them and clamps what a pack supplies, so
/// a bad value can never collapse or explode the dock.
/// </summary>
public static class DockStyleTokens
{
    /// <summary>A token key, its built-in default and the range a theme pack value is clamped to.</summary>
    public readonly record struct Token(string Key, double Default, double Min, double Max);

    /// <summary>Inner gap between the dock edge and the first item (left on a bottom dock, top on a side dock).</summary>
    public static readonly Token ContentPaddingStart = new("DockContentPaddingStart", 10, 0, 64);

    /// <summary>Inner gap between the last item and the dock edge (right on a bottom dock, bottom on a side dock).</summary>
    public static readonly Token ContentPaddingEnd = new("DockContentPaddingEnd", 10, 0, 64);

    /// <summary>Outer gap between a floating dock and the left screen edge (top edge for side docks).</summary>
    public static readonly Token SideInsetLeft = new("DockSideInsetLeft", 12, 0, 200);

    /// <summary>Outer gap between a floating dock and the right screen edge (bottom edge for side docks).</summary>
    public static readonly Token SideInsetRight = new("DockSideInsetRight", 12, 0, 200);

    /// <summary>Outer left gap of a full-width dock; edge-to-edge (Fill) mode always uses zero.</summary>
    public static readonly Token FullWidthSideInsetLeft = new("DockFullWidthSideInsetLeft", 6, 0, 200);

    /// <summary>Outer right gap of a full-width dock; edge-to-edge (Fill) mode always uses zero.</summary>
    public static readonly Token FullWidthSideInsetRight = new("DockFullWidthSideInsetRight", 6, 0, 200);

    /// <summary>Peak fisheye scale. 1 turns the growth off while keeping the hover icon swap.</summary>
    public static readonly Token HoverScale = new("DockHoverScale", 1.5, 1.0, 2.0);

    /// <summary>Distance of the running indicator from the screen-side edge of its button.</summary>
    public static readonly Token IndicatorGap = new("DockIndicatorGap", 1, 0, 12);

    /// <summary>Gap on each side of every pinned tray icon (the space between two icons is twice this).</summary>
    public static readonly Token PinnedTrayIconSpacing = new("PinnedTrayIconSpacing", 1, 0, 16);

    /// <summary>Every token in this class, for documentation checks and diagnostics.</summary>
    public static IReadOnlyList<Token> All { get; } =
    [
        ContentPaddingStart, ContentPaddingEnd, SideInsetLeft, SideInsetRight,
        FullWidthSideInsetLeft, FullWidthSideInsetRight, HoverScale, IndicatorGap, PinnedTrayIconSpacing
    ];

    /// <summary>
    /// Reads <paramref name="token"/> through <paramref name="lookup"/> (normally <c>TryFindResource</c>). Missing,
    /// non-numeric or non-finite values fall back to the default; numbers outside the range are clamped.
    /// </summary>
    public static double Read(Token token, Func<string, object?> lookup)
    {
        var value = lookup(token.Key) switch
        {
            double d => d,
            float f => f,
            int i => i,
            _ => double.NaN
        };
        return double.IsFinite(value) ? Math.Clamp(value, token.Min, token.Max) : token.Default;
    }
}
