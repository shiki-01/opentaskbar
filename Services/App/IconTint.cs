using System.Globalization;

namespace OpenTaskbar.Services;

/// <summary>
/// Pure pixel math for tinted app icons, in the spirit of tinted home screen icons: every pixel keeps its
/// lightness and transparency while its hue and saturation are replaced by the tint color's, so a whole dock reads
/// as one color family. <see cref="Strength"/> blends between the original (0) and the fully tinted icon (1).
/// Colors are "#RRGGBB" strings so they round-trip through settings JSON unchanged.
/// </summary>
public static class IconTint
{
    /// <summary>Per-app override value meaning "never tint this app".</summary>
    public const string NoTint = "none";

    /// <summary>Parses "#RRGGBB" or "#AARRGGBB" (alpha ignored); null when the text is not a color.</summary>
    public static (byte R, byte G, byte B)? ParseColor(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var hex = text.Trim().TrimStart('#');
        if (hex.Length == 8) hex = hex[2..];
        if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
            return null;
        return ((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    /// <summary>Formats a color as "#RRGGBB".</summary>
    public static string FormatColor(byte r, byte g, byte b) =>
        string.Create(CultureInfo.InvariantCulture, $"#{r:X2}{g:X2}{b:X2}");

    /// <summary>
    /// The tint color for an app: its own override wins ("none" disables tinting for it), otherwise the global tint.
    /// Returns null when the app is not tinted.
    /// </summary>
    public static string? ResolveColor(string? globalColor, IReadOnlyDictionary<string, string>? overrides, params string?[] keys)
    {
        if (overrides is not null)
        {
            foreach (var key in keys)
            {
                if (string.IsNullOrWhiteSpace(key)) continue;
                foreach (var (candidate, value) in overrides)
                {
                    if (!string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(value, NoTint, StringComparison.OrdinalIgnoreCase)) return null;
                    if (ParseColor(value) is not null) return value;
                }
            }
        }
        return ParseColor(globalColor) is not null ? globalColor : null;
    }

    /// <summary>Clamps a tint strength to 0–1; non-finite values mean full strength.</summary>
    public static double Strength(double value) => double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 1;

    /// <summary>Clamps a brightness shift to -1 (black) … 0 (unchanged) … 1 (white); non-finite values mean 0.</summary>
    public static double Brightness(double value) => double.IsFinite(value) ? Math.Clamp(value, -1, 1) : 0;

    /// <summary>
    /// Shifts a lightness (0–1) by <paramref name="brightness"/>: positive values move it toward white and negative
    /// values toward black, proportionally, so the icon keeps its internal contrast at moderate settings.
    /// </summary>
    public static double ShiftLightness(double lightness, double brightness)
    {
        var shift = Brightness(brightness);
        var l = Math.Clamp(lightness, 0, 1);
        return shift >= 0 ? l + (1 - l) * shift : l * (1 + shift);
    }

    /// <summary>
    /// Tints straight (non-premultiplied) BGRA pixels in place: hue and saturation come from the tint, lightness and
    /// alpha stay, and <paramref name="strength"/> mixes the result with the original.
    /// </summary>
    public static void Apply(Span<byte> bgra, (byte R, byte G, byte B) tint, double strength, double brightness = 0)
    {
        var amount = Strength(strength);
        var shift = Brightness(brightness);
        if (amount <= 0 && shift == 0) return;
        var (tintHue, tintSaturation, _) = ToHsl(tint.R, tint.G, tint.B);
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            if (bgra[i + 3] == 0) continue;
            var b = bgra[i];
            var g = bgra[i + 1];
            var r = bgra[i + 2];
            var (hue, saturation, lightness) = ToHsl(r, g, b);
            var shifted = ShiftLightness(lightness, shift);
            // The brightness shift applies to the whole result, the tint only as far as the strength goes.
            var (tr, tg, tb) = FromHsl(tintHue, tintSaturation, shifted);
            var (or, og, ob) = shift == 0 ? (r, g, b) : FromHsl(hue, saturation, shifted);
            bgra[i] = Mix(ob, tb, amount);
            bgra[i + 1] = Mix(og, tg, amount);
            bgra[i + 2] = Mix(or, tr, amount);
        }
    }

    private static byte Mix(byte from, byte to, double amount) =>
        (byte)Math.Clamp(Math.Round(from + (to - from) * amount), 0, 255);

    /// <summary>RGB (0–255) to hue (0–360), saturation and lightness (0–1).</summary>
    public static (double H, double S, double L) ToHsl(byte r, byte g, byte b)
    {
        double rd = r / 255.0, gd = g / 255.0, bd = b / 255.0;
        var max = Math.Max(rd, Math.Max(gd, bd));
        var min = Math.Min(rd, Math.Min(gd, bd));
        var l = (max + min) / 2;
        if (max - min < 1e-9) return (0, 0, l);
        var d = max - min;
        var s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        double h;
        if (max == rd) h = (gd - bd) / d + (gd < bd ? 6 : 0);
        else if (max == gd) h = (bd - rd) / d + 2;
        else h = (rd - gd) / d + 4;
        return (h * 60, s, l);
    }

    /// <summary>Hue (0–360), saturation and lightness (0–1) to RGB (0–255).</summary>
    public static (byte R, byte G, byte B) FromHsl(double h, double s, double l)
    {
        if (s <= 1e-9)
        {
            var gray = ToByte(l);
            return (gray, gray, gray);
        }
        var q = l < 0.5 ? l * (1 + s) : l + s - l * s;
        var p = 2 * l - q;
        var hk = h / 360;
        return (ToByte(HueToRgb(p, q, hk + 1.0 / 3)), ToByte(HueToRgb(p, q, hk)), ToByte(HueToRgb(p, q, hk - 1.0 / 3)));
    }

    private static double HueToRgb(double p, double q, double t)
    {
        if (t < 0) t += 1;
        if (t > 1) t -= 1;
        if (t < 1.0 / 6) return p + (q - p) * 6 * t;
        if (t < 1.0 / 2) return q;
        if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
        return p;
    }

    private static byte ToByte(double unit) => (byte)Math.Clamp(Math.Round(unit * 255), 0, 255);
}
