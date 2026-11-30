namespace OpenTaskbar.Services;

/// <summary>
/// Which part of the theme editor's dock preview a token affects, so hovering a field can outline it. Pure and
/// name-based: explicit entries first, then prefix rules. Tokens that the dock does not draw (menus, popups,
/// Settings) map to null and highlight nothing.
/// </summary>
public static class ThemePreviewRegions
{
    public const string Frame = "frame";
    public const string Padding = "padding";
    public const string Insets = "insets";
    public const string Start = "start";
    public const string ShellButton = "shell";
    public const string AppIcon = "icon";
    public const string Hover = "hover";
    public const string Indicator = "indicator";
    public const string Widget = "widget";
    public const string Text = "text";
    public const string Tray = "tray";

    private static readonly Dictionary<string, string> Exact = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DockContentPaddingStart"] = Padding,
        ["DockContentPaddingEnd"] = Padding,
        ["DockSideInsetLeft"] = Insets,
        ["DockSideInsetRight"] = Insets,
        ["DockFullWidthSideInsetLeft"] = Insets,
        ["DockFullWidthSideInsetRight"] = Insets,
        ["DockHoverScale"] = Hover,
        ["DockButtonHover"] = Hover,
        ["DockButtonPressed"] = Hover,
        ["IconHoverGlow"] = Hover,
        ["ShellButtonHover"] = ShellButton,
        ["ShellButtonPressed"] = ShellButton,
        ["IconForeground"] = ShellButton,
        ["WindowsLogoBrush"] = Start,
        ["AccentBrush"] = Indicator,
        ["IndicatorBrush"] = Indicator,
        ["IndicatorForegroundBrush"] = Indicator,
        ["PinnedTrayIconSpacing"] = Tray,
        ["TextPrimary"] = Text,
        ["TextSecondary"] = Text,
        ["TextMuted"] = Text,
        ["InterfaceFont"] = Text,
        ["TextSizeBody"] = Text,
        ["TextSizeCaption"] = Text,
        ["ControlRadius"] = AppIcon,
        ["DockWidgetSurface"] = Widget,
        ["DockWidgetRadius"] = Widget,
        ["DockWidgetPadding"] = Widget,
        ["DockWidgetActionRadius"] = Widget,
        ["DockBackgroundMode"] = Frame
    };

    private static readonly (string Prefix, string Region)[] Prefixes =
    [
        ("DockIndicator", Indicator),
        ("StartTile", Start),
        ("StartLogo", Start),
        ("Widget", Widget),
        ("DockShadow", Frame),
        ("DockMaterial", Frame),
        ("DockBorder", Frame),
        ("DockRadius", Frame),
        ("DockInner", Frame),
        ("DockHighlight", Frame),
        ("DockSheen", Frame)
    ];

    /// <summary>The preview region <paramref name="token"/> affects, or null when the dock preview does not show it.</summary>
    public static string? RegionFor(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        if (Exact.TryGetValue(token, out var region)) return region;
        foreach (var (prefix, mapped) in Prefixes)
        {
            if (token.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return mapped;
        }
        return null;
    }
}
