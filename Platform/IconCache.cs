using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia.Media.Imaging;

namespace LaunchBoard.Platform;

/// <summary>
/// Pulls the real icon out of an exe, shortcut or folder on Windows so the launcher looks like the thing
/// it launches. On any other OS, or on any failure, the caller falls back to the drawn glyph.
/// </summary>
public static class IconCache
{
    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static void Clear() => Cache.Clear();

    /// <summary>The icon inside an exe or shortcut. Cached per path.</summary>
    public static Bitmap? Get(string? path) => Load(path, 0);

    /// <summary>
    /// The folder icon Windows itself draws, at the size the tile needs, so a folder button carries the
    /// same folder Explorer shows instead of a glyph we paint. Cached per path and size.
    /// </summary>
    public static Bitmap? GetFolder(string? path, int px) => Load(path, Math.Clamp(px, 16, 256));

    private static Bitmap? Load(string? path, int px)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var key = px <= 0 ? path : path + "|" + px;
        if (Cache.TryGetValue(key, out var known)) return known;
        Bitmap? result = null;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                result = px > 0 ? ShellIcon(path, true) : FileIcon(path);
            }
            catch
            {
                result = null;
            }
        }
        Cache[key] = result;
        return result;
    }

    private static Bitmap? FileIcon(string path)
    {
        if (!File.Exists(path)) return null;
        using var icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
        if (icon is null) return null;
        using var bmp = icon.ToBitmap();
        return ToAvalonia(bmp);
    }

    private static Bitmap? ToAvalonia(System.Drawing.Bitmap bmp)
    {
        using var ms = new MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        ms.Position = 0;
        return new Bitmap(ms);
    }

    // ---- shell interop ----

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
    private const uint SHGFI_SYSICONINDEX = 0x000004000;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;
    private const int SHIL_LARGE = 0;
    private const int SHIL_EXTRALARGE = 2;
    private const int SHIL_JUMBO = 4;
    private const int ILD_TRANSPARENT = 0x1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }

    [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IImageList
    {
        [PreserveSig] int Add(IntPtr hbmImage, IntPtr hbmMask, out int pi);
        [PreserveSig] int ReplaceIcon(int i, IntPtr hicon, out int pi);
        [PreserveSig] int SetOverlayImage(int iImage, int iOverlay);
        [PreserveSig] int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
        [PreserveSig] int AddMasked(IntPtr hbmImage, int crMask, out int pi);
        [PreserveSig] int Draw(IntPtr pimldp);
        [PreserveSig] int Remove(int i);
        [PreserveSig] int GetIcon(int i, int flags, out IntPtr picon);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [DllImport("shell32.dll")]
    private static extern int SHGetImageList(int iImageList, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IImageList? ppv);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    /// <summary>
    /// Asks the shell for the index of the folder icon, then takes it out of the biggest system image list
    /// so it stays sharp when the tile is large. A path that does not exist still gets the plain folder
    /// icon, because the attributes say "directory" and the call is told not to touch the disk.
    /// </summary>
    private static Bitmap? ShellIcon(string path, bool asFolder)
    {
        var attrs = asFolder ? FILE_ATTRIBUTE_DIRECTORY : 0u;
        var info = new SHFILEINFO();
        var flags = SHGFI_SYSICONINDEX;
        if (!Directory.Exists(path)) flags |= SHGFI_USEFILEATTRIBUTES;
        if (SHGetFileInfo(path, attrs, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), flags) == IntPtr.Zero) return null;

        var iid = typeof(IImageList).GUID;
        foreach (var shil in new[] { SHIL_JUMBO, SHIL_EXTRALARGE, SHIL_LARGE })
        {
            IImageList? list = null;
            try
            {
                if (SHGetImageList(shil, ref iid, out list) != 0 || list is null) continue;
                var hIcon = IntPtr.Zero;
                if (list.GetIcon(info.iIcon, ILD_TRANSPARENT, out hIcon) != 0 || hIcon == IntPtr.Zero) continue;
                try
                {
                    using var icon = System.Drawing.Icon.FromHandle(hIcon);
                    using var bmp = icon.ToBitmap();
                    var result = ToAvalonia(bmp);
                    if (result is not null && result.PixelSize.Width >= 16) return result;
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
            catch
            {
                // try the next image list
            }
            finally
            {
                if (list is not null) Marshal.ReleaseComObject(list);
            }
        }

        // Last resort: the plain icon the classic call hands back.
        var plain = new SHFILEINFO();
        var plainFlags = SHGFI_ICON | SHGFI_LARGEICON;
        if (!Directory.Exists(path)) plainFlags |= SHGFI_USEFILEATTRIBUTES;
        if (SHGetFileInfo(path, attrs, ref plain, (uint)Marshal.SizeOf<SHFILEINFO>(), plainFlags) == IntPtr.Zero) return null;
        if (plain.hIcon == IntPtr.Zero) return null;
        try
        {
            using var icon = System.Drawing.Icon.FromHandle(plain.hIcon);
            using var bmp = icon.ToBitmap();
            return ToAvalonia(bmp);
        }
        finally
        {
            DestroyIcon(plain.hIcon);
        }
    }

    /// <summary>
    /// Reports what the shell hands back for a folder without building a UI bitmap, so the selftest can
    /// check the shell lookup in a plain console run where no drawing backend exists.
    /// </summary>
    public static string ProbeFolder(string path)
    {
        if (!OperatingSystem.IsWindows()) return "not Windows";
        var attrs = FILE_ATTRIBUTE_DIRECTORY;
        var info = new SHFILEINFO();
        var flags = SHGFI_SYSICONINDEX;
        if (!Directory.Exists(path)) flags |= SHGFI_USEFILEATTRIBUTES;
        if (SHGetFileInfo(path, attrs, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), flags) == IntPtr.Zero) return "SHGetFileInfo gave nothing";

        var iid = typeof(IImageList).GUID;
        foreach (var shil in new[] { SHIL_JUMBO, SHIL_EXTRALARGE, SHIL_LARGE })
        {
            IImageList? list = null;
            try
            {
                if (SHGetImageList(shil, ref iid, out list) != 0 || list is null) continue;
                var hIcon = IntPtr.Zero;
                if (list.GetIcon(info.iIcon, ILD_TRANSPARENT, out hIcon) != 0 || hIcon == IntPtr.Zero) continue;
                try
                {
                    using var icon = System.Drawing.Icon.FromHandle(hIcon);
                    using var bmp = icon.ToBitmap();
                    return $"{bmp.Width}x{bmp.Height} from image list {shil}";
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
            catch (Exception ex)
            {
                return "threw " + ex.GetType().Name + ": " + ex.Message;
            }
            finally
            {
                if (list is not null) Marshal.ReleaseComObject(list);
            }
        }
        return "no image list gave an icon";
    }
}
