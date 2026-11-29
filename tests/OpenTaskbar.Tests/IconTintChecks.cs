using OpenTaskbar.Services;

/// <summary>Pure checks for tinted icons: color parsing, per-app resolution and the pixel transform.</summary>
internal static class IconTintChecks
{
    public static int Run()
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks++;
        }

        Check(IconTint.ParseColor("#3B82F6") == ((byte)0x3B, (byte)0x82, (byte)0xF6)
              && IconTint.ParseColor("FF3B82F6") == ((byte)0x3B, (byte)0x82, (byte)0xF6),
            "Colors must parse with or without '#' and with an ignored alpha byte.");
        Check(IconTint.ParseColor("#12345") is null && IconTint.ParseColor("blue") is null && IconTint.ParseColor(null) is null,
            "Anything that is not a hex color must be rejected.");
        Check(IconTint.FormatColor(0x3B, 0x82, 0xF6) == "#3B82F6", "Colors must format as #RRGGBB.");

        // Resolution: an app's own choice wins, "none" opts out, otherwise the global tint applies.
        var overrides = new Dictionary<string, string> { ["C:\\A.exe"] = "#FF0000", ["c:\\b.exe"] = "none", ["C:\\C.exe"] = "junk" };
        Check(IconTint.ResolveColor("#00FF00", overrides, "c:\\a.exe") == "#FF0000", "An app's own color must win.");
        Check(IconTint.ResolveColor("#00FF00", overrides, "C:\\B.exe") is null, "\"none\" must keep an app untinted.");
        Check(IconTint.ResolveColor("#00FF00", overrides, "C:\\C.exe") == "#00FF00"
              && IconTint.ResolveColor("#00FF00", overrides, "C:\\D.exe") == "#00FF00",
            "Unusable or missing overrides must fall back to the global tint.");
        Check(IconTint.ResolveColor(null, overrides, "C:\\D.exe") is null && IconTint.ResolveColor(null, overrides, "C:\\A.exe") == "#FF0000",
            "Without a global tint only apps with their own color are tinted.");

        // Strength.
        Check(IconTint.Strength(2) == 1 && IconTint.Strength(-1) == 0 && IconTint.Strength(double.NaN) == 1,
            "Strength must clamp to 0..1 and treat invalid values as full.");

        // Pixel transform: hue and saturation follow the tint, lightness and alpha stay.
        byte[] pixels =
        [
            0, 0, 255, 255,       // red, opaque (BGRA)
            200, 200, 200, 128,   // light gray, half transparent
            0, 0, 0, 0            // transparent
        ];
        var original = pixels.ToArray();
        IconTint.Apply(pixels, (0, 0, 255), 1);
        var (h0, s0, l0) = IconTint.ToHsl(pixels[2], pixels[1], pixels[0]);
        var (_, _, origL0) = IconTint.ToHsl(original[2], original[1], original[0]);
        Check(Math.Abs(h0 - 240) < 1 && s0 > 0.99 && Math.Abs(l0 - origL0) < 0.01 && pixels[3] == 255,
            "A tinted pixel must take the tint hue and saturation and keep its lightness and alpha.");
        var (h1, _, l1) = IconTint.ToHsl(pixels[6], pixels[5], pixels[4]);
        Check(Math.Abs(h1 - 240) < 1 && Math.Abs(l1 - IconTint.ToHsl(200, 200, 200).L) < 0.01 && pixels[7] == 128,
            "Gray pixels must be tinted too, keeping their lightness and alpha.");
        Check(pixels.AsSpan(8, 4).SequenceEqual(original.AsSpan(8, 4)), "Fully transparent pixels must stay untouched.");

        var untouched = original.ToArray();
        IconTint.Apply(untouched, (0, 0, 255), 0);
        Check(untouched.SequenceEqual(original), "Zero strength must leave the icon unchanged.");
        var half = original.ToArray();
        IconTint.Apply(half, (0, 0, 255), 0.5);
        Check(half[2] > pixels[2] && half[2] < original[2], "Half strength must land between the original and the tint.");

        // Brightness: positive values move toward white, negative toward black, 0 changes nothing.
        Check(IconTint.ShiftLightness(0.4, 0) == 0.4 && Math.Abs(IconTint.ShiftLightness(0.4, 0.5) - 0.7) < 1e-9
              && Math.Abs(IconTint.ShiftLightness(0.4, -0.5) - 0.2) < 1e-9
              && IconTint.ShiftLightness(0.4, 1) == 1 && IconTint.ShiftLightness(0.4, -1) == 0,
            "Lightness shifts must move proportionally toward white or black.");
        Check(IconTint.Brightness(3) == 1 && IconTint.Brightness(-3) == -1 && IconTint.Brightness(double.NaN) == 0,
            "Brightness must clamp to -1..1 and treat invalid values as unchanged.");
        var brighter = original.ToArray();
        IconTint.Apply(brighter, (0, 0, 255), 1, 0.5);
        Check(IconTint.ToHsl(brighter[2], brighter[1], brighter[0]).L > l0 + 0.1 && brighter[3] == 255,
            "A positive brightness must brighten tinted pixels and keep alpha.");
        var darkerOnly = original.ToArray();
        IconTint.Apply(darkerOnly, (0, 0, 255), 0, -0.5);
        var (dh, _, dl) = IconTint.ToHsl(darkerOnly[2], darkerOnly[1], darkerOnly[0]);
        Check(dl < origL0 - 0.1 && (dh < 1 || dh > 359),
            "Brightness must still apply at zero strength, keeping the original hue.");

        // HSL round trip.
        foreach (var (r, g, b) in new (byte, byte, byte)[] { (12, 200, 99), (255, 255, 255), (0, 0, 0), (128, 64, 32) })
        {
            var (h, s, l) = IconTint.ToHsl(r, g, b);
            var back = IconTint.FromHsl(h, s, l);
            Check(Math.Abs(back.R - r) <= 1 && Math.Abs(back.G - g) <= 1 && Math.Abs(back.B - b) <= 1,
                $"HSL must round-trip ({r},{g},{b}).");
        }
        return checks;
    }
}
