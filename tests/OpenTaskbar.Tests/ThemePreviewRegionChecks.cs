using OpenTaskbar.Services;

/// <summary>Which part of the theme editor's dock preview each token outlines.</summary>
internal static class ThemePreviewRegionChecks
{
    public static int Run()
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks++;
        }

        Check(DockStyleTokens.All.All(token => ThemePreviewRegions.RegionFor(token.Key) is not null),
            "Every code-applied dock style token must outline something in the preview.");
        Check(ThemePreviewRegions.RegionFor("DockContentPaddingStart") == ThemePreviewRegions.Padding
              && ThemePreviewRegions.RegionFor("DockSideInsetRight") == ThemePreviewRegions.Insets
              && ThemePreviewRegions.RegionFor("DockFullWidthSideInsetLeft") == ThemePreviewRegions.Insets,
            "Padding and inset tokens must outline the gaps they control.");
        foreach (var token in new[] { "DockIndicatorRunningWidth", "DockIndicatorActiveOpacity", "DockIndicatorGap", "AccentBrush" })
            Check(ThemePreviewRegions.RegionFor(token) == ThemePreviewRegions.Indicator, $"{token} must outline the running indicator.");
        Check(ThemePreviewRegions.RegionFor("DockButtonHover") == ThemePreviewRegions.Hover
              && ThemePreviewRegions.RegionFor("DockHoverScale") == ThemePreviewRegions.Hover,
            "Hover tokens must outline the hovered icon.");
        Check(ThemePreviewRegions.RegionFor("DockMaterial") == ThemePreviewRegions.Frame
              && ThemePreviewRegions.RegionFor("DockShadowBlur") == ThemePreviewRegions.Frame
              && ThemePreviewRegions.RegionFor("DockRadius") == ThemePreviewRegions.Frame,
            "Dock surface tokens must outline the dock frame.");
        Check(ThemePreviewRegions.RegionFor("WidgetCard") == ThemePreviewRegions.Widget
              && ThemePreviewRegions.RegionFor("DockWidgetRadius") == ThemePreviewRegions.Widget
              && ThemePreviewRegions.RegionFor("TextPrimary") == ThemePreviewRegions.Text,
            "Widget and text tokens must outline the widget card and its text.");
        Check(ThemePreviewRegions.RegionFor("windowslogobrush") == ThemePreviewRegions.Start,
            "Lookup must ignore case.");
        Check(ThemePreviewRegions.RegionFor("MenuMaterial") is null && ThemePreviewRegions.RegionFor("SettingsBackground") is null
              && ThemePreviewRegions.RegionFor(null) is null && ThemePreviewRegions.RegionFor(" ") is null,
            "Tokens the dock does not draw must outline nothing.");
        return checks;
    }
}
