using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Media.Imaging;

namespace LaunchBoard.Platform;

/// <summary>
/// Pulls the real icon out of an exe or shortcut on Windows so the launcher looks like the thing it
/// launches. On any other OS, or on any failure, the caller falls back to the drawn glyph.
/// </summary>
public static class IconCache
{
    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static void Clear() => Cache.Clear();

    public static Bitmap? Get(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (Cache.TryGetValue(path, out var known)) return known;
        Bitmap? result = null;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                if (File.Exists(path))
                {
                    using var icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
                    if (icon is not null)
                    {
                        using var bmp = icon.ToBitmap();
                        using var ms = new MemoryStream();
                        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                        ms.Position = 0;
                        result = new Bitmap(ms);
                    }
                }
            }
            catch
            {
                result = null;
            }
        }
        Cache[path] = result;
        return result;
    }
}
