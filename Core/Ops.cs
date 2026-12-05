using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LaunchBoard.Core;

public static class ItemOps
{
    public static void CopyInto(Store from, Store to)
    {
        to.Pages = from.Pages.Select(p => p.Clone()).ToList();
        to.ActivePage = Math.Clamp(from.ActivePage, 0, Math.Max(0, to.Pages.Count - 1));
    }

    public static void MoveMany(Store store, string fromPageId, IEnumerable<string> ids, string toPageId, int insertIndex)
    {
        var src = store.PageById(fromPageId) ?? throw new ArgumentException("source page not found");
        var dst = store.PageById(toPageId) ?? throw new ArgumentException("target page not found");
        var set = new HashSet<string>(ids);
        var moving = src.Items.Where(i => set.Contains(i.Id)).ToList();
        if (moving.Count == 0) return;

        var index = insertIndex;
        if (ReferenceEquals(src, dst) || src.Id == dst.Id)
        {
            var removedBefore = 0;
            for (var i = 0; i < src.Items.Count && i < insertIndex; i++)
                if (set.Contains(src.Items[i].Id)) removedBefore++;
            index -= removedBefore;
        }
        src.Items.RemoveAll(i => set.Contains(i.Id));
        index = Math.Clamp(index, 0, dst.Items.Count);
        dst.Items.InsertRange(index, moving);
    }

    public static void DeleteMany(Store store, string pageId, IEnumerable<string> ids)
    {
        var page = store.PageById(pageId);
        if (page is null) return;
        var set = new HashSet<string>(ids);
        page.Items.RemoveAll(i => set.Contains(i.Id));
    }

    public static void Rename(Store store, string pageId, string itemId, string newName)
    {
        var page = store.PageById(pageId);
        var item = page?.Items.FirstOrDefault(i => i.Id == itemId);
        if (item is not null) item.Name = newName;
    }

    public static LauncherItem FromPath(string path)
    {
        var isDir = Directory.Exists(path);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var kind = isDir ? ItemKind.Folder
            : ext is ".exe" or ".bat" or ".cmd" or ".msi" ? ItemKind.App
            : ext is ".url" or ".webloc" ? ItemKind.Url
            : ItemKind.Doc;
        var name = isDir ? new DirectoryInfo(path).Name
            : ext is ".exe" or ".bat" or ".cmd" ? Path.GetFileNameWithoutExtension(path)
            : Path.GetFileName(path);
        return new LauncherItem { Name = name, Target = path, Kind = kind };
    }

    public static List<LauncherItem> RegisterPaths(Store store, string pageId, IEnumerable<string> paths)
    {
        var page = store.PageById(pageId);
        var added = new List<LauncherItem>();
        if (page is null) return added;
        foreach (var p in paths)
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            var item = FromPath(p);
            if (page.Items.Any(i => string.Equals(i.Target, item.Target, StringComparison.OrdinalIgnoreCase))) continue;
            page.Items.Add(item);
            added.Add(item);
        }
        return added;
    }

    /// <summary>
    /// Moves launcher items into a folder item on the same page. The folder keeps them as its own
    /// contents, so opening it shows the same grid as the main window rather than a flat list.
    /// </summary>
    public static int MoveIntoFolder(Store store, string pageId, IEnumerable<string> ids, string folderId)
    {
        var page = store.PageById(pageId);
        if (page is null) return 0;
        var folder = page.Items.FirstOrDefault(i => i.Id == folderId && i.Kind == ItemKind.Folder);
        if (folder is null) return 0;
        var set = new HashSet<string>(ids);
        var moving = page.Items.Where(i => i.Id != folderId && set.Contains(i.Id)).ToList();
        if (moving.Count == 0) return 0;
        page.Items.RemoveAll(i => moving.Contains(i));
        folder.Children.AddRange(moving);
        return moving.Count;
    }

    public static int InsertIndexForId(Page page, string? beforeItemId)
    {
        if (string.IsNullOrEmpty(beforeItemId)) return page.Items.Count;
        var idx = page.Items.FindIndex(i => i.Id == beforeItemId);
        return idx < 0 ? page.Items.Count : idx;
    }
}

public sealed class UndoStack
{
    private readonly List<(string Label, Store Snapshot)> _undo = new();
    private readonly List<(string Label, Store Snapshot)> _redo = new();

    public int Depth => _undo.Count;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public string UndoLabel => CanUndo ? _undo[^1].Label : "";
    public string RedoLabel => CanRedo ? _redo[^1].Label : "";

    public void Push(string label, Store current)
    {
        _undo.Add((label, current.Clone()));
        _redo.Clear();
        if (_undo.Count > 40) _undo.RemoveAt(0);
    }

    public bool Undo(Store live)
    {
        if (!CanUndo) return false;
        var (label, snap) = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add((label, live.Clone()));
        ItemOps.CopyInto(snap, live);
        return true;
    }

    public bool Redo(Store live)
    {
        if (!CanRedo) return false;
        var (label, snap) = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add((label, live.Clone()));
        ItemOps.CopyInto(snap, live);
        return true;
    }

    public void Clear() { _undo.Clear(); _redo.Clear(); }
}
