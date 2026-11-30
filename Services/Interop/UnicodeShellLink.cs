using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenTaskbar.Services;

/// <summary>
/// Reads and writes .lnk shortcuts through the Unicode shell link API (IShellLinkW + IPersistFile).
/// WScript.Shell goes through the system ANSI code page, so on, say, a Japanese system a path such as
/// "…\Masaüstü\OpenTaskbar.exe" reads back as "…\Masa?st?\…" and is written back broken. These methods keep every
/// character of the path.
/// </summary>
internal static class UnicodeShellLink
{
    private const uint StgmRead = 0x00000000;
    private const uint StgmReadWrite = 0x00000002;
    private const uint SlgpRawPath = 0x00000004;
    private const int PathCapacity = 32768;

    /// <summary>The stored target, working directory and arguments of a shortcut, or null when it cannot be read.</summary>
    internal static (string TargetPath, string WorkingDirectory, string Arguments)? Read(string shortcutPath)
    {
        if (string.IsNullOrWhiteSpace(shortcutPath) || !File.Exists(shortcutPath)) return null;
        return Use(shortcutPath, StgmRead, (link, _) =>
        {
            // The raw path keeps environment variables unexpanded and does not try to resolve a missing target.
            var target = new StringBuilder(PathCapacity);
            if (link.GetPath(target, target.Capacity, nint.Zero, SlgpRawPath) < 0) target.Clear();
            var directory = new StringBuilder(PathCapacity);
            if (link.GetWorkingDirectory(directory, directory.Capacity) < 0) directory.Clear();
            var arguments = new StringBuilder(PathCapacity);
            if (link.GetArguments(arguments, arguments.Capacity) < 0) arguments.Clear();
            return ((string, string, string)?)(target.ToString().Trim(), directory.ToString().Trim(), arguments.ToString());
        });
    }

    /// <summary>Points an existing shortcut at <paramref name="targetPath"/>, keeping its arguments, icon and hotkey.</summary>
    internal static bool Retarget(string shortcutPath, string targetPath, string workingDirectory) =>
        Use(shortcutPath, StgmReadWrite, (link, file) =>
        {
            if (link.SetPath(targetPath) < 0) return false;
            if (workingDirectory.Length > 0 && link.SetWorkingDirectory(workingDirectory) < 0) return false;
            return file.Save(shortcutPath, true) >= 0;
        });

    /// <summary>Creates (or overwrites) a shortcut. Used by the tests to build startup folders.</summary>
    internal static bool Create(string shortcutPath, string targetPath, string workingDirectory, string arguments)
    {
        object? com = null;
        try
        {
            com = new ShellLinkCoClass();
            if (com is not IShellLinkW link || com is not IPersistFile file) return false;
            if (link.SetPath(targetPath) < 0) return false;
            if (link.SetWorkingDirectory(workingDirectory) < 0) return false;
            if (arguments.Length > 0 && link.SetArguments(arguments) < 0) return false;
            return file.Save(shortcutPath, true) >= 0;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException or IOException)
        {
            AppLog.Warning($"Shortcut '{shortcutPath}' could not be created: {ex.Message}");
            return false;
        }
        finally
        {
            if (com is not null && Marshal.IsComObject(com)) _ = Marshal.FinalReleaseComObject(com);
        }
    }

    private static T? Use<T>(string shortcutPath, uint mode, Func<IShellLinkW, IPersistFile, T> action)
    {
        object? com = null;
        try
        {
            com = new ShellLinkCoClass();
            if (com is not IShellLinkW link || com is not IPersistFile file) return default;
            if (file.Load(shortcutPath, mode) < 0) return default;
            return action(link, file);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException or IOException)
        {
            AppLog.Warning($"Shortcut '{shortcutPath}' could not be accessed: {ex.Message}");
            return default;
        }
        finally
        {
            if (com is not null && Marshal.IsComObject(com)) _ = Marshal.FinalReleaseComObject(com);
        }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLinkCoClass
    {
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, nint pfd, uint fFlags);
        [PreserveSig] int GetIDList(out nint ppidl);
        [PreserveSig] int SetIDList(nint pidl);
        [PreserveSig] int GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        [PreserveSig] int SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        [PreserveSig] int GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        [PreserveSig] int SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        [PreserveSig] int GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        [PreserveSig] int SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        [PreserveSig] int GetHotkey(out ushort pwHotkey);
        [PreserveSig] int SetHotkey(ushort wHotkey);
        [PreserveSig] int GetShowCmd(out int piShowCmd);
        [PreserveSig] int SetShowCmd(int iShowCmd);
        [PreserveSig] int GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        [PreserveSig] int SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        [PreserveSig] int SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        [PreserveSig] int Resolve(nint hwnd, uint fFlags);
        [PreserveSig] int SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport, Guid("0000010B-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPersistFile
    {
        [PreserveSig] int GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        [PreserveSig] int Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        [PreserveSig] int Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        [PreserveSig] int SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        [PreserveSig] int GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }
}
