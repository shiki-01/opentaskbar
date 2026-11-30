using OpenTaskbar.Services;

/// <summary>Text on the Windows accent color picks whichever of black or white contrasts more.</summary>
internal static class AccentContrastChecks
{
    public static int Run()
    {
        var checks = 0;
        static double Luminance(byte r, byte g, byte b)
        {
            static double Linear(byte channel) => channel / 255d <= 0.04045
                ? channel / 255d / 12.92 : Math.Pow((channel / 255d + 0.055) / 1.055, 2.4);
            return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
        }

        var worst = double.MaxValue;
        for (var r = 0; r <= 255; r += 15)
        for (var g = 0; g <= 255; g += 15)
        for (var b = 0; b <= 255; b += 15)
        {
            var l = Luminance((byte)r, (byte)g, (byte)b);
            var contrast = ThemeManager.PrefersDarkText((byte)r, (byte)g, (byte)b)
                ? (l + 0.05) / 0.05
                : 1.05 / (l + 0.05);
            worst = Math.Min(worst, contrast);
        }
        if (worst < 4.5) throw new InvalidOperationException($"Accent text must reach 4.5:1 on every accent (worst {worst:0.00}).");
        checks++;

        // #0077DD: white reaches only ~4.48:1, black ~4.68:1, so black wins; pure blue keeps white text.
        if (!ThemeManager.PrefersDarkText(0x00, 0x77, 0xDD) || ThemeManager.PrefersDarkText(0x00, 0x00, 0xFF)
            || !ThemeManager.PrefersDarkText(0xFF, 0xD7, 0x00)
            || ThemeManager.PrefersDarkText(0, 0, 0) || !ThemeManager.PrefersDarkText(255, 255, 255))
            throw new InvalidOperationException("Dark and light accents must get the expected text color.");
        checks++;
        return checks;
    }
}
