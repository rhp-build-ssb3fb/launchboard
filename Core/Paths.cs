using System;
using System.IO;

namespace LaunchBoard.Core;

/// <summary>
/// Portable paths. A target that starts with ".\" lives next to the executable, so the whole
/// folder can be copied to another machine and still work, the way CLaunch's portable mode does.
/// </summary>
public static class PathTools
{
    public static string AppDir => AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);

    public static bool IsRelative(string path) =>
        !string.IsNullOrEmpty(path) && (path.StartsWith(@".\") || path.StartsWith("./") || path.StartsWith(@"..\"));

    public static string ToAbsolute(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !IsRelative(path)) return path;
        try
        {
            var cleaned = path.Substring(2);
            return Path.GetFullPath(Path.Combine(AppDir, cleaned));
        }
        catch { return path; }
    }

    public static string ToRelative(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) return path;
        try
        {
            var rel = Path.GetRelativePath(AppDir, path);
            // Windows returns the path unchanged when the two live on different drives,
            // so a rooted result means "not inside the app folder".
            if (Path.IsPathRooted(rel) || rel.StartsWith("..")) return path;
            rel = rel.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            return "." + Path.DirectorySeparatorChar + rel;
        }
        catch { return path; }
    }

    public static string Resolve(string path) => ToAbsolute(path);
}
