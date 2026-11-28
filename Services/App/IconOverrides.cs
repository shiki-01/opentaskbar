using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace OpenTaskbar.Services;

/// <summary>
/// Pure helpers for personal icon overrides (<c>DockSettings.IconOverrides</c>): a map from an app's dock key or a
/// special item key (<c>@start</c>, <c>@search</c>, …) to an image file the user picked, copied into the
/// <c>Icons</c> folder next to the settings file. A personal override wins over the theme pack and the original icon.
/// </summary>
public static class IconOverrides
{
    /// <summary>Folder (beside settings.json) that holds the copied override images.</summary>
    public const string FolderName = "Icons";

    // Special item keys. The first three match IconPack's keys so theme packs and personal overrides agree.
    public const string StartKey = "@start";
    public const string RecycleBinKey = "@recyclebin";
    public const string RecycleBinFullKey = "@recyclebin-full";
    public const string SearchKey = "@search";
    public const string TaskViewKey = "@taskview";
    public const string FjordFilesKey = "@fjord-files";

    /// <summary>Image types an override may use; the same set icon packs accept.</summary>
    public static readonly string[] ImageExtensions = [".png", ".ico", ".jpg", ".jpeg", ".bmp"];

    /// <summary>Largest image file accepted for an override (5 MB).</summary>
    public const long MaxImageBytes = 5 * 1024 * 1024;

    private const int MaxFileNameLength = 128;

    /// <summary>Lookup order for the Recycle Bin: the full image when full, falling back to the empty one.</summary>
    public static string[] RecycleBinKeys(bool full) => full ? [RecycleBinFullKey, RecycleBinKey] : [RecycleBinKey];

    /// <summary>Whether <paramref name="path"/> has an extension an override may use.</summary>
    public static bool IsSupportedImage(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a stored value is a bare image file name. Anything with a directory part, a parent reference or an
    /// unsupported extension is ignored, so a hand-edited settings file can never point outside the Icons folder.
    /// </summary>
    public static bool IsSafeFileName(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && name.Length <= MaxFileNameLength
        && name.IndexOfAny([.. Path.GetInvalidFileNameChars(), '/', '\\', ':']) < 0
        && name != "." && name != ".."
        && !name.Contains("..", StringComparison.Ordinal)
        && IsSupportedImage(name);

    /// <summary>The stored file name for the first of <paramref name="keys"/> that has a usable override.</summary>
    public static string? FindFileName(IReadOnlyDictionary<string, string>? map, params string?[] keys)
    {
        if (map is null || map.Count == 0) return null;
        foreach (var key in keys)
        {
            if (string.IsNullOrWhiteSpace(key)) continue;
            foreach (var (candidate, file) in map)
            {
                if (string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase) && IsSafeFileName(file)) return file;
            }
        }
        return null;
    }

    /// <summary>
    /// File name for a newly imported image: a hash of the key (so it never contains path characters), a unique
    /// suffix (so replacing an image never reuses a cached decode) and the source extension.
    /// </summary>
    public static string NewFileName(string key, string sourcePath, string uniqueSuffix)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key.ToUpperInvariant())))[..16].ToLowerInvariant();
        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        var suffix = new string(uniqueSuffix.Where(char.IsAsciiLetterOrDigit).Take(32).ToArray());
        return $"{hash}-{suffix}{extension}";
    }

    /// <summary>A copy of <paramref name="map"/> with <paramref name="key"/> set to <paramref name="fileName"/>.</summary>
    public static IReadOnlyDictionary<string, string> With(IReadOnlyDictionary<string, string>? map, string key, string fileName)
    {
        var result = Copy(map);
        foreach (var existing in result.Keys.Where(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)).ToList())
            result.Remove(existing);
        result[key] = fileName;
        return result;
    }

    /// <summary>A copy of <paramref name="map"/> without <paramref name="key"/>; null when nothing is left.</summary>
    public static IReadOnlyDictionary<string, string>? Without(IReadOnlyDictionary<string, string>? map, string key)
    {
        var result = Copy(map);
        foreach (var existing in result.Keys.Where(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)).ToList())
            result.Remove(existing);
        return result.Count == 0 ? null : result;
    }

    /// <summary>Files in the Icons folder that no override references any more and can be deleted.</summary>
    public static IReadOnlyList<string> UnreferencedFiles(IReadOnlyDictionary<string, string>? map, IEnumerable<string> fileNames)
    {
        var used = new HashSet<string>(map?.Values ?? [], StringComparer.OrdinalIgnoreCase);
        return fileNames.Where(name => IsSafeFileName(name) && !used.Contains(name)).ToArray();
    }

    private static Dictionary<string, string> Copy(IReadOnlyDictionary<string, string>? map)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in map ?? new Dictionary<string, string>())
        {
            if (!string.IsNullOrWhiteSpace(key) && IsSafeFileName(value)) result[key] = value;
        }
        return result;
    }
}
