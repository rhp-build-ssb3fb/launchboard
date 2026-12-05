using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LaunchBoard.Core;

/// <summary>
/// Adding things by dropping them: files and folders dropped on the grid become items, dropped on a
/// folder tile they go inside that folder, and a name that is already on the page is never overwritten.
/// Kept free of any UI type so the selftest can run the same code in a plain console.
/// </summary>
public static class DropOps
{
    /// <summary>A name that is free on the page: the plain one, else "name (2)", "name (3)" and so on.</summary>
    public static string UniqueName(Page page, string wanted)
    {
        var baseName = string.IsNullOrWhiteSpace(wanted) ? "item" : wanted.Trim();
        bool Taken(string candidate) => page.Items.Any(i => !i.IsEmpty &&
            string.Equals(i.Name, candidate, StringComparison.CurrentCultureIgnoreCase));
        if (!Taken(baseName)) return baseName;
        var ext = Path.GetExtension(baseName);
        var stem = ext.Length > 0 && ext.Length < baseName.Length ? baseName.Substring(0, baseName.Length - ext.Length) : baseName;
        if (stem.Length == 0) { stem = baseName; ext = ""; }
        for (var n = 2; n < 1000; n++)
        {
            var candidate = stem + " (" + n + ")" + ext;
            if (!Taken(candidate)) return candidate;
        }
        return stem + " (" + Guid.NewGuid().ToString("N").Substring(0, 4) + ")" + ext;
    }

    /// <summary>
    /// One item per path, inserted at the given slot in the order the drop gave them. A path whose name
    /// is already on the page is still added: the newcomer is renamed, so nothing is overwritten or
    /// quietly skipped.
    /// </summary>
    public static List<LauncherItem> AddPaths(Store store, string pageId, IEnumerable<string> paths, int slot)
    {
        var added = new List<LauncherItem>();
        var page = store.PageById(pageId);
        if (page is null) return added;
        var at = Math.Clamp(slot, 0, page.Items.Count);
        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path)) continue;
            var item = ItemOps.FromPath(path);
            item.Name = UniqueName(page, item.Name);
            page.Items.Insert(at, item);
            at++;
            added.Add(item);
        }
        return added;
    }

    /// <summary>
    /// Puts dropped paths inside a folder. Moving is the plain drop; holding Ctrl copies instead. A name
    /// already in the folder gets a free one rather than replacing what is there. The folder menu lists
    /// the same directory, so what lands here is exactly what the menu shows.
    /// </summary>
    public static (int done, string error) IntoFolder(IEnumerable<string> paths, string folderPath, bool copy)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath)) return (0, "");
        var done = 0;
        try
        {
            foreach (var raw in paths)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var path = raw.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (path.Length == 0) continue;
                var name = Path.GetFileName(path);
                if (string.IsNullOrEmpty(name)) continue;
                var dest = FreePath(folderPath, name);
                if (Directory.Exists(path))
                {
                    if (copy) CopyFolder(path, dest);
                    else Directory.Move(path, dest);
                }
                else if (File.Exists(path))
                {
                    if (copy) File.Copy(path, dest, false);
                    else File.Move(path, dest, false);
                }
                else
                {
                    continue;
                }
                done++;
            }
        }
        catch (Exception ex)
        {
            return (done, ex.Message);
        }
        return (done, "");
    }

    /// <summary>A path in the folder that nothing else uses, keeping the extension: "a.txt" then "a (2).txt".</summary>
    public static string FreePath(string folderPath, string name)
    {
        var candidate = Path.Combine(folderPath, name);
        if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        var stem = Path.GetFileNameWithoutExtension(name);
        var ext = Path.GetExtension(name);
        if (string.IsNullOrEmpty(stem)) stem = name;
        for (var n = 2; n < 1000; n++)
        {
            candidate = Path.Combine(folderPath, stem + " (" + n + ")" + ext);
            if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        }
        return Path.Combine(folderPath, stem + " (" + Guid.NewGuid().ToString("N").Substring(0, 4) + ")" + ext);
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), false);
        foreach (var dir in Directory.GetDirectories(from)) CopyFolder(dir, Path.Combine(to, Path.GetFileName(dir)));
    }
}
