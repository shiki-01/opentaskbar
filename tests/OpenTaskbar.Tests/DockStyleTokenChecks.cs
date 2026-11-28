using OpenTaskbar.Services;

/// <summary>Pure checks for the code-applied dock style tokens: defaults, fallbacks and clamping.</summary>
internal static class DockStyleTokenChecks
{
    public static int Run()
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks++;
        }

        // Defaults reproduce the previous hard-coded geometry, so a dock without a theme pack looks unchanged.
        static object? None(string _) => null;
        Check(DockStyleTokens.Read(DockStyleTokens.ContentPaddingStart, None) == 10
              && DockStyleTokens.Read(DockStyleTokens.ContentPaddingEnd, None) == 10,
            "Dock content padding must default to the previous 10 DIP.");
        Check(DockStyleTokens.Read(DockStyleTokens.SideInsetLeft, None) == 12
              && DockStyleTokens.Read(DockStyleTokens.SideInsetRight, None) == 12,
            "Floating dock side insets must default to the previous 12 DIP.");
        Check(DockStyleTokens.Read(DockStyleTokens.FullWidthSideInsetLeft, None) == 6
              && DockStyleTokens.Read(DockStyleTokens.FullWidthSideInsetRight, None) == 6,
            "Full-width dock side insets must default to the previous 6 DIP.");
        Check(DockStyleTokens.Read(DockStyleTokens.HoverScale, None) == DockMetrics.HoverScale,
            "The magnification peak must default to DockMetrics.HoverScale.");
        Check(DockStyleTokens.Read(DockStyleTokens.IndicatorGap, None) == 1
              && DockStyleTokens.Read(DockStyleTokens.PinnedTrayIconSpacing, None) == 1,
            "Indicator gap and tray spacing must default to the previous 1 DIP.");

        // Theme values are used, clamped to a safe range, and ignored when unusable.
        Check(DockStyleTokens.Read(DockStyleTokens.ContentPaddingStart, _ => 24.0) == 24,
            "A valid theme value must be used as is.");
        Check(DockStyleTokens.Read(DockStyleTokens.HoverScale, _ => 3.0) == 2.0
              && DockStyleTokens.Read(DockStyleTokens.HoverScale, _ => 0.5) == 1.0,
            "The magnification peak must stay between 1.0 and 2.0.");
        Check(DockStyleTokens.Read(DockStyleTokens.SideInsetLeft, _ => -5.0) == 0,
            "Negative insets must clamp to zero.");
        Check(DockStyleTokens.Read(DockStyleTokens.ContentPaddingEnd, _ => 1000.0) == DockStyleTokens.ContentPaddingEnd.Max,
            "Oversized padding must clamp to the token maximum.");
        Check(DockStyleTokens.Read(DockStyleTokens.PinnedTrayIconSpacing, _ => 3) == 3,
            "Integer resource values must be accepted.");
        Check(DockStyleTokens.Read(DockStyleTokens.IndicatorGap, _ => double.NaN) == 1
              && DockStyleTokens.Read(DockStyleTokens.IndicatorGap, _ => "wide") == 1,
            "Non-finite or non-numeric values must fall back to the default.");

        // Every token has a unique key and a default inside its own range.
        Check(DockStyleTokens.All.Select(token => token.Key).Distinct(StringComparer.Ordinal).Count() == DockStyleTokens.All.Count,
            "Style token keys must be unique.");
        Check(DockStyleTokens.All.All(token => token.Min <= token.Default && token.Default <= token.Max),
            "Every style token default must lie inside its range.");

        return checks;
    }
}
