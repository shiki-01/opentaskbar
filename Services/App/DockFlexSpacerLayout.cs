namespace OpenTaskbar.Services;

/// <summary>
/// Pure, deterministic helpers for flexible dock spacers: the <c>spacer:&lt;id&gt;</c> order tokens and the way the
/// free length of a full-width dock is shared between spacers at rest and taken back while magnification expands.
/// </summary>
public static class DockFlexSpacerLayout
{
    /// <summary>Prefix of every flexible spacer token stored in <c>DockSettings.DockItemOrder</c>.</summary>
    public const string TokenPrefix = "spacer:";

    /// <summary>Whether <paramref name="token"/> names a flexible spacer.</summary>
    public static bool IsSpacerToken(string? token) =>
        token is not null
        && token.Length > TokenPrefix.Length
        && token.StartsWith(TokenPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns a spacer token that is not used in <paramref name="order"/>: <c>spacer:1</c>, <c>spacer:2</c>, … using
    /// the smallest free number. Tokens must be unique because the dock keys its elements by token.
    /// </summary>
    public static string NextSpacerToken(IEnumerable<string> order)
    {
        var used = new HashSet<string>(order.Where(IsSpacerToken), StringComparer.OrdinalIgnoreCase);
        for (var id = 1; ; id++)
        {
            var token = TokenPrefix + id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!used.Contains(token)) return token;
        }
    }

    /// <summary>
    /// Inserts a new spacer token right after the last app, group or folder stack, so a fresh spacer separates the
    /// launcher items from whatever follows them (typically widgets). Without such items it goes after the leading
    /// pinned shell buttons. A token that is already present is returned unchanged.
    /// </summary>
    public static IReadOnlyList<string> InsertSpacer(
        IReadOnlyList<string> order,
        string spacerToken,
        IReadOnlyCollection<string> pinnedLeadTokens)
    {
        if (order.Contains(spacerToken, StringComparer.OrdinalIgnoreCase)) return order.ToArray();

        var result = order.ToList();
        var index = result.FindLastIndex(IsLauncherToken);
        if (index < 0)
            index = result.FindLastIndex(token => pinnedLeadTokens.Contains(token, StringComparer.OrdinalIgnoreCase));
        result.Insert(index + 1, spacerToken);
        return result;
    }

    /// <summary>Removes one spacer token (or every spacer token when <paramref name="spacerToken"/> is null).</summary>
    public static IReadOnlyList<string> RemoveSpacers(IReadOnlyList<string> order, string? spacerToken = null) =>
        order.Where(token => spacerToken is null
                ? !IsSpacerToken(token)
                : !string.Equals(token, spacerToken, StringComparison.OrdinalIgnoreCase))
            .ToArray();

    /// <summary>
    /// Shares the free length of the dock equally between <paramref name="count"/> spacers. The free length is
    /// floored to whole DIPs first so rounding can never push the content past the viewport and show scroll
    /// indicators; the leftover DIPs go one each to the first spacers. A negative, non-finite or zero free length
    /// (overflowing or non-full-width dock) yields zero-length spacers.
    /// </summary>
    public static double[] Distribute(double freeLength, int count)
    {
        if (count <= 0) return [];
        var lengths = new double[count];
        if (!double.IsFinite(freeLength) || freeLength < 1.0) return lengths;

        var total = Math.Floor(freeLength);
        var share = Math.Floor(total / count);
        var remainder = (int)(total - share * count);
        for (var i = 0; i < count; i++)
        {
            lengths[i] = share + (i < remainder ? 1.0 : 0.0);
        }
        return lengths;
    }

    /// <summary>
    /// Takes <paramref name="amount"/> DIPs back from resting spacer lengths, as evenly as possible: spacers that
    /// run out stay at zero and the remainder is shared by the others. Used while magnified slots grow so the
    /// strip keeps its resting extent instead of overflowing. The total taken never exceeds the total rest length.
    /// </summary>
    public static double[] Shrink(IReadOnlyList<double> restLengths, double amount)
    {
        var count = restLengths.Count;
        var lengths = new double[count];
        for (var i = 0; i < count; i++)
        {
            var rest = restLengths[i];
            lengths[i] = double.IsFinite(rest) && rest > 0 ? rest : 0.0;
        }
        if (count == 0 || !double.IsFinite(amount) || amount <= 0) return lengths;

        var remaining = amount;
        // Water-filling: each round removes an equal share from every spacer that still has length left.
        while (remaining > 1e-9)
        {
            var active = 0;
            var smallest = double.PositiveInfinity;
            foreach (var length in lengths)
            {
                if (length <= 0) continue;
                active++;
                if (length < smallest) smallest = length;
            }
            if (active == 0) break;

            var share = Math.Min(remaining / active, smallest);
            for (var i = 0; i < count; i++)
            {
                if (lengths[i] <= 0) continue;
                lengths[i] = Math.Max(0.0, lengths[i] - share);
            }
            remaining -= share * active;
        }
        return lengths;
    }

    /// <summary>Width a new fixed spacer starts with (DIP).</summary>
    public const double DefaultFixedWidth = 24;

    /// <summary>Smallest and largest width a fixed spacer may have (DIP).</summary>
    public const double MinFixedWidth = 1, MaxFixedWidth = 400;

    /// <summary>
    /// The fixed width of <paramref name="token"/> from <c>DockSettings.FixedSpacerWidths</c>, clamped to the allowed
    /// range, or null when the spacer is flexible.
    /// </summary>
    public static double? FixedWidth(IReadOnlyDictionary<string, int>? widths, string token)
    {
        if (widths is null) return null;
        foreach (var (key, value) in widths)
        {
            if (string.Equals(key, token, StringComparison.OrdinalIgnoreCase))
                return Math.Clamp(value, MinFixedWidth, MaxFixedWidth);
        }
        return null;
    }

    /// <summary>Parses a width typed by the user ("32", " 32 px") into the allowed range; null when unusable.</summary>
    public static int? ParseFixedWidth(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var digits = new string(text.Trim().TakeWhile(char.IsAsciiDigit).ToArray());
        if (!int.TryParse(digits, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var width))
            return null;
        return width is >= (int)MinFixedWidth and <= (int)MaxFixedWidth ? width : null;
    }

    /// <summary>
    /// A copy of the width map with <paramref name="token"/> set to <paramref name="width"/> (fixed) or removed when
    /// <paramref name="width"/> is null (flexible). Entries for tokens no longer in <paramref name="order"/> are dropped,
    /// and an empty map becomes null.
    /// </summary>
    public static IReadOnlyDictionary<string, int>? WithFixedWidth(
        IReadOnlyDictionary<string, int>? widths, IReadOnlyList<string> order, string token, int? width)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in widths ?? new Dictionary<string, int>())
        {
            if (IsSpacerToken(key) && order.Contains(key, StringComparer.OrdinalIgnoreCase)) result[key] = value;
        }
        if (width is { } fixedWidth) result[token] = (int)Math.Clamp(fixedWidth, MinFixedWidth, MaxFixedWidth);
        else result.Remove(token);
        return result.Count == 0 ? null : result;
    }

    private static bool IsLauncherToken(string token) =>
        token.StartsWith("app:", StringComparison.OrdinalIgnoreCase)
        || token.StartsWith("group:", StringComparison.OrdinalIgnoreCase)
        || token.StartsWith("stack:", StringComparison.OrdinalIgnoreCase);
}
