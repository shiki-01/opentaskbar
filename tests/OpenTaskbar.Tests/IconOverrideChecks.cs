using OpenTaskbar.Services;

/// <summary>Pure checks for personal icon overrides: lookup, file-name safety, import names and cleanup.</summary>
internal static class IconOverrideChecks
{
    public static int Run(bool includeIconPackKeys = true)
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks++;
        }

        if (includeIconPackKeys)
        {
            Check(IconOverrides.StartKey == IconPack.StartKey
                  && IconOverrides.RecycleBinKey == IconPack.RecycleBinKey
                  && IconOverrides.RecycleBinFullKey == IconPack.RecycleBinFullKey,
                "Personal override keys must match the icon pack's special keys.");
        }

        // Lookup: first matching key wins, keys are case-insensitive, unsafe values are ignored.
        var map = new Dictionary<string, string>
        {
            [@"C:\Apps\Code.exe"] = "aaaa-1.png",
            ["@START"] = "bbbb-2.ico",
            ["@recyclebin"] = "cccc-3.png",
            ["evil"] = @"..\..\settings.json",
            ["evil2"] = @"C:\Windows\x.png",
            ["evil3"] = "payload.exe"
        };
        Check(IconOverrides.FindFileName(map, "missing", @"c:\apps\code.exe") == "aaaa-1.png",
            "Lookup must fall through to later keys and ignore case.");
        Check(IconOverrides.FindFileName(map, IconOverrides.StartKey) == "bbbb-2.ico",
            "Special item keys must match regardless of case.");
        Check(IconOverrides.FindFileName(map, "evil") is null
              && IconOverrides.FindFileName(map, "evil2") is null
              && IconOverrides.FindFileName(map, "evil3") is null,
            "Values with paths, parent references or non-image extensions must be ignored.");
        Check(IconOverrides.FindFileName(null, "x") is null && IconOverrides.FindFileName(map, null, "") is null,
            "Missing maps and empty keys must find nothing.");

        // The full Recycle Bin falls back to the empty image; the empty one never uses the full image.
        Check(IconOverrides.FindFileName(map, IconOverrides.RecycleBinKeys(full: true)) == "cccc-3.png",
            "A full Recycle Bin must fall back to the empty override.");
        var fullOnly = new Dictionary<string, string> { [IconOverrides.RecycleBinFullKey] = "dddd-4.png" };
        Check(IconOverrides.FindFileName(fullOnly, IconOverrides.RecycleBinKeys(full: false)) is null,
            "An empty Recycle Bin must not use the full override.");

        // Safe file names.
        Check(IconOverrides.IsSafeFileName("0123abcd-1a2b.png") && IconOverrides.IsSafeFileName("x.JPEG"),
            "Plain image file names must be accepted.");
        Check(!IconOverrides.IsSafeFileName("a/b.png") && !IconOverrides.IsSafeFileName(@"a\b.png")
              && !IconOverrides.IsSafeFileName("..png") && !IconOverrides.IsSafeFileName("c:x.png")
              && !IconOverrides.IsSafeFileName("x.svg") && !IconOverrides.IsSafeFileName(" ")
              && !IconOverrides.IsSafeFileName(new string('a', 200) + ".png"),
            "Directory parts, drive prefixes, unsupported types and oversized names must be rejected.");

        // Import names: derived from the key, never containing path characters, unique per import.
        var first = IconOverrides.NewFileName(@"C:\Apps\Code.exe|--profile ""a b""", @"D:\Pictures\Icon.PNG", "1a2b");
        var second = IconOverrides.NewFileName(@"C:\Apps\Code.exe|--profile ""a b""", @"D:\Pictures\Icon.PNG", "1a2c");
        Check(IconOverrides.IsSafeFileName(first) && first.EndsWith(".png", StringComparison.Ordinal),
            "Imported file names must be safe and keep the (lower-cased) image extension.");
        Check(first != second && first[..16] == second[..16],
            "Re-importing for the same key must change the name but keep the key prefix.");
        Check(IconOverrides.NewFileName("@start", "x.png", "1") != IconOverrides.NewFileName("@search", "x.png", "1"),
            "Different keys must produce different names.");
        Check(IconOverrides.NewFileName("@START", "x.png", "1") == IconOverrides.NewFileName("@start", "x.png", "1"),
            "Key case must not change the name.");
        Check(IconOverrides.IsSafeFileName(IconOverrides.NewFileName("k", "x.png", @"..\/:*?")),
            "Path characters in the unique suffix must be dropped.");

        // With / Without.
        var added = IconOverrides.With(map, "@start", "eeee-5.png");
        Check(IconOverrides.FindFileName(added, "@start") == "eeee-5.png" && added.Count(pair => pair.Key.Equals("@start", StringComparison.OrdinalIgnoreCase)) == 1,
            "Setting an override must replace an existing entry with a differently cased key.");
        Check(!added.ContainsKey("evil") && !added.ContainsKey("evil2") && !added.ContainsKey("evil3"),
            "Rewriting the map must drop unsafe entries.");
        Check(IconOverrides.FindFileName(IconOverrides.Without(added, "@START"), "@start") is null,
            "Removing an override must ignore key case.");
        Check(IconOverrides.Without(new Dictionary<string, string> { ["k"] = "a.png" }, "k") is null,
            "Removing the last override must leave no map at all.");

        // Cleanup: only unreferenced, safe image files are offered for deletion.
        var orphans = IconOverrides.UnreferencedFiles(added, ["aaaa-1.png", "eeee-5.png", "bbbb-2.ico", "notes.txt", "old-9.png"]);
        Check(orphans.SequenceEqual(["bbbb-2.ico", "old-9.png"]),
            "Cleanup must list only image files no override references.");

        return checks;
    }
}
