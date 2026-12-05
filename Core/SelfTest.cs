using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LaunchBoard.Core;

public static class SelfTest
{
    private sealed record Row(string Name, bool Pass, string Detail);

    public static int Run(string? outPath = null)
    {
        try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { }
        var rows = new List<Row>();
        void Check(string name, Func<(bool ok, string detail)> fn)
        {
            try
            {
                var (ok, detail) = fn();
                rows.Add(new Row(name, ok, detail));
            }
            catch (Exception ex)
            {
                rows.Add(new Row(name, false, "threw " + ex.GetType().Name + ": " + ex.Message));
            }
        }

        Check("arabic.diacritics", () =>
        {
            var got = ArabicText.Normalize("\u0645\u064E\u062F\u0652\u0631\u064E\u0633\u064E\u0629");
            return (got == "\u0645\u062F\u0631\u0633\u0647", $"\u0645\u064E\u062F\u0652\u0631\u064E\u0633\u064E\u0629 -> {got}");
        });

        Check("arabic.alef", () =>
        {
            var s = SearchEngine.Score("\u0627\u062D\u0645\u062F", "\u0623\u062D\u0645\u062F \u0639\u0644\u064A", "", 0);
            return (s > 0, $"query \u0627\u062D\u0645\u062F vs name \u0623\u062D\u0645\u062F -> score {s}");
        });

        Check("arabic.taa", () =>
        {
            var s = SearchEngine.Score("\u0645\u062F\u0631\u0633\u0647", "\u0645\u062F\u0631\u0633\u0629 \u0627\u0644\u0646\u0648\u0631", "", 0);
            return (s > 0, $"query \u0645\u062F\u0631\u0633\u0647 vs \u0645\u062F\u0631\u0633\u0629 -> score {s}");
        });

        Check("arabic.digits", () =>
        {
            var got = ArabicText.Normalize("\u0661\u0662\u0663 \u06F4\u06F5");
            return (got == "123 45", $"\u0661\u0662\u0663 \u06F4\u06F5 -> {got}");
        });

        Check("latin.typo", () =>
        {
            var s = SearchEngine.Score("chrme", "Chrome", "", 0);
            var t = SearchEngine.Score("chrme", "Terminal", "", 0);
            return (s > 0 && t < 0, $"chrme vs Chrome = {s}, vs Terminal = {t}");
        });

        Check("alias.match", () =>
        {
            var store = Store.CreateDefault();
            var hits = SearchEngine.Search(store, "\u0645\u062A\u0635\u0641\u062D");
            return (hits.Count > 0 && hits[0].Item.Name == "Chrome", $"alias search -> {(hits.Count > 0 ? hits[0].Item.Name : "none")}");
        });

        Check("search.submenu", () =>
        {
            var store = Store.CreateDefault();
            var menu = new LauncherItem { Name = "Dev tools", Kind = ItemKind.Menu };
            menu.Children.Add(new LauncherItem { Name = "Docker Desktop", Target = "docker.exe" });
            store.Pages[0].Items.Add(menu);
            var hits = SearchEngine.Search(store, "docker");
            return (hits.Count == 1 && hits[0].Path.Contains("Dev tools"), $"path = {(hits.Count > 0 ? hits[0].Path : "none")}");
        });

        Check("search.rank.prefix", () =>
        {
            var a = SearchEngine.Score("term", "Terminal", "", 0);
            var b = SearchEngine.Score("term", "Windows Terminal", "", 0);
            return (a > b, $"prefix {a} > mid-word {b}");
        });

        Check("search.rank.usage", () =>
        {
            var store = Store.CreateDefault();
            store.Pages[0].Items.Add(new LauncherItem { Name = "Terminal old", Target = "a.exe", UseCount = 0 });
            var t = store.Pages[0].Items.First(i => i.Name == "Terminal");
            t.UseCount = 7;
            var hits = SearchEngine.Search(store, "terminal");
            return (hits.Count >= 2 && hits[0].Item.UseCount == 7, $"first = {(hits.Count > 0 ? hits[0].Item.Name : "none")}");
        });

        Check("layout.no.reshuffle", () =>
        {
            var cols = 6;
            var ok = true;
            var detail = "";
            var baseCell = LayoutEngine.Cell(13, cols);
            foreach (var s in new[] { 0.7, 1.0, 1.3, 2.0 })
            {
                var m = LayoutEngine.Metrics(s);
                var c = LayoutEngine.Cell(13, cols);
                var (x, y) = LayoutEngine.Position(13, cols, m);
                var expectedX = m.Pad + baseCell.Col * m.Cell;
                var expectedY = m.Pad + baseCell.Row * m.Cell;
                if (c != baseCell || Math.Abs(x - expectedX) > 0.001 || Math.Abs(y - expectedY) > 0.001) ok = false;
                detail += $"{s:0.0}x->{c.Row},{c.Col} ";
            }
            return (ok, "index 13 stays in its cell: " + detail.Trim());
        });

        Check("layout.scale.bounds", () =>
        {
            var m1 = LayoutEngine.Metrics(1.0);
            var m2 = LayoutEngine.Metrics(1.6);
            var ratio = m2.Button / m1.Button;
            var clamped = LayoutEngine.Metrics(5.0).Button == LayoutEngine.Metrics(2.0).Button;
            return (Math.Abs(ratio - 1.6) < 0.001 && clamped, $"button ratio {ratio:0.000}, clamp at max = {clamped}");
        });

        Check("layout.columns", () =>
        {
            var m = LayoutEngine.Metrics(1.0);
            var c1 = LayoutEngine.ColumnsFor(500, m);
            var c2 = LayoutEngine.ColumnsFor(1000, m);
            var c3 = LayoutEngine.ColumnsFor(1000, LayoutEngine.Metrics(1.6));
            return (c2 > c1 && c3 < c2, $"500px->{c1}, 1000px->{c2}, 1000px@1.6x->{c3}");
        });

        Check("move.many.order", () =>
        {
            var store = Store.CreateDefault();
            var a = store.Pages[0];
            var b = store.Pages[1];
            var ids = new[] { a.Items[1].Id, a.Items[3].Id, a.Items[5].Id };
            var movedNames = new[] { a.Items[1].Name, a.Items[3].Name, a.Items[5].Name };
            var aBefore = a.Items.Select(i => i.Id).ToList();
            ItemOps.MoveMany(store, a.Id, ids, b.Id, 2);
            var bNames = b.Items.Skip(2).Take(3).Select(i => i.Name).ToArray();
            var aLeft = a.Items.Select(i => i.Id).ToList();
            var expectedLeft = aBefore.Where(id => !ids.Contains(id)).ToList();
            var ok = bNames.SequenceEqual(movedNames) && aLeft.SequenceEqual(expectedLeft);
            return (ok, $"moved [{string.Join(", ", bNames)}], page A kept {aLeft.Count} of {aBefore.Count}");
        });

        Check("move.undo.exact", () =>
        {
            var store = Store.CreateDefault();
            var before = string.Join("|", store.Pages.SelectMany(p => p.Items).Select(i => i.Id));
            var undo = new UndoStack();
            undo.Push("move", store);
            var a = store.Pages[0];
            var b = store.Pages[2];
            ItemOps.MoveMany(store, a.Id, new[] { a.Items[0].Id, a.Items[2].Id }, b.Id, 0);
            var changed = string.Join("|", store.Pages.SelectMany(p => p.Items).Select(i => i.Id));
            undo.Undo(store);
            var after = string.Join("|", store.Pages.SelectMany(p => p.Items).Select(i => i.Id));
            return (changed != before && after == before, $"changed={changed != before}, restored={after == before}");
        });

        Check("delete.undo.index", () =>
        {
            var store = Store.CreateDefault();
            var page = store.Pages[0];
            var names = page.Items.Select(i => i.Name).ToList();
            var undo = new UndoStack();
            undo.Push("delete", store);
            ItemOps.DeleteMany(store, page.Id, new[] { page.Items[2].Id, page.Items[3].Id });
            var deleted = page.Items.Count == names.Count - 2;
            undo.Undo(store);
            var restored = store.Pages[0].Items.Select(i => i.Name).SequenceEqual(names);
            return (deleted && restored, $"deleted={deleted}, order restored={restored}");
        });

        Check("undo.redo", () =>
        {
            var store = Store.CreateDefault();
            var undo = new UndoStack();
            var count0 = store.Pages[0].Items.Count;
            undo.Push("delete", store);
            ItemOps.DeleteMany(store, store.Pages[0].Id, new[] { store.Pages[0].Items[0].Id });
            undo.Undo(store);
            var back = store.Pages[0].Items.Count == count0;
            undo.Redo(store);
            var again = store.Pages[0].Items.Count == count0 - 1;
            return (back && again, $"undo={back}, redo={again}");
        });

        Check("store.roundtrip", () =>
        {
            var store = Store.CreateDefault();
            store.Settings.Language = "en";
            store.Settings.Scale = 1.35;
            var path = Path.Combine(Path.GetTempPath(), "lb-selftest-" + Guid.NewGuid().ToString("N") + ".json");
            StoreIO.Save(store, path);
            var loaded = StoreIO.Load(path);
            File.Delete(path);
            var samePages = loaded.Pages.Count == store.Pages.Count &&
                            loaded.Pages.Zip(store.Pages).All(p => p.First.Name == p.Second.Name && p.First.Items.Count == p.Second.Items.Count);
            var sameSettings = loaded.Settings.Language == "en" && Math.Abs(loaded.Settings.Scale - 1.35) < 0.0001;
            return (samePages && sameSettings, $"{loaded.Pages.Count} pages, lang {loaded.Settings.Language}, scale {loaded.Settings.Scale:0.00}");
        });

        Check("store.backup", () =>
        {
            var dir = Path.Combine(Path.GetTempPath(), "lb-bak-" + Guid.NewGuid().ToString("N"));
            var path = Path.Combine(dir, "launchboard.json");
            StoreIO.Save(Store.CreateDefault(), path);
            var b1 = StoreIO.Backup(Store.CreateDefault(), path);
            var list = StoreIO.ListBackups(path);
            Directory.Delete(dir, true);
            return (File.Exists(b1) == false && list.Count == 1, $"backups listed = {list.Count}");
        });

        Check("theme.five", () =>
        {
            var names = LaunchBoard.Ui.Palette.Names;
            var windows = names.Select(n => LaunchBoard.Ui.Palette.For(n).Window.ToString()).ToList();
            var distinct = windows.Distinct().Count();
            return (names.Length == 5 && distinct == 5 && names[0] == "dark", $"{names.Length} themes, {distinct} distinct, first {names[0]}");
        });

        Check("theme.default.dark", () =>
        {
            var fresh = new Store();
            return (fresh.Settings.Theme == "dark", "first launch theme = " + fresh.Settings.Theme);
        });

        Check("size.per.page", () =>
        {
            var store = Store.CreateDefault();
            store.Pages[0].Size = ItemSize.Small;
            store.Pages[1].Size = ItemSize.Large;
            var dir = Path.Combine(Path.GetTempPath(), "lb-size-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "store.json");
            StoreIO.Save(store, path);
            var back = StoreIO.Load(path);
            Directory.Delete(dir, true);
            var small = LayoutEngine.Metrics(1.0, ItemSize.Small).Button;
            var large = LayoutEngine.Metrics(1.0, ItemSize.Large).Button;
            return (back.Pages[0].Size == ItemSize.Small && back.Pages[1].Size == ItemSize.Large && small < large,
                $"kept {back.Pages[0].Size}/{back.Pages[1].Size}, small {small:0} < large {large:0}");
        });

        Check("paths.portable", () =>
        {
            var inside = Path.Combine(PathTools.AppDir, "tools", "run.exe");
            var rel = PathTools.ToRelative(inside);
            var abs = PathTools.ToAbsolute(rel);
            var outside = Path.Combine(Path.GetTempPath(), "elsewhere.exe");
            var untouched = PathTools.ToRelative(outside);
            return (PathTools.IsRelative(rel) && string.Equals(abs, inside, StringComparison.Ordinal) && untouched == outside,
                $"{rel} -> {abs}");
        });

        Check("recent.cap", () =>
        {
            var store = Store.CreateDefault();
            store.Settings.RecentMax = 3;
            for (var i = 0; i < 6; i++) store.NoteLaunch("id" + i);
            store.NoteLaunch("id5");
            var ok = store.Recent.Count == 3 && store.Recent[0] == "id5" && store.Recent[1] == "id4";
            return (ok, "recent = " + string.Join(",", store.Recent));
        });

        Check("focus.existing.default", () =>
        {
            var item = new LauncherItem();
            var tool = new LauncherItem { Kind = ItemKind.Special, SpecialAction = "power" };
            return (item.FocusIfRunning && tool.IsSpecial, $"new item focuses an open window = {item.FocusIfRunning}, tool item = {tool.IsSpecial}");
        });

        Check("search.tooltip", () =>
        {
            var store = Store.CreateDefault();
            store.Settings.SearchTooltips = false;
            store.Pages[0].Items[0].Tooltip = "browser for work";
            var off = SearchEngine.Search(store, "work").Count(h => h.Item.Name == "Chrome");
            store.Settings.SearchTooltips = true;
            var on = SearchEngine.Search(store, "work").Count(h => h.Item.Name == "Chrome");
            return (off == 0 && on == 1, $"tooltip hits off {off}, on {on}");
        });

        Check("i18n.complete", () =>
        {
            var missing = I18n.Keys.Where(k => string.IsNullOrWhiteSpace(I18n.T("ar", k)) || string.IsNullOrWhiteSpace(I18n.T("en", k))).ToList();
            return (missing.Count == 0, $"{I18n.Keys.Count()} keys, missing {missing.Count}");
        });

        Check("arabic.count.bands", () =>
        {
            static string Bare(string s) => new(s.Where(c => c < '\u064B' || c > '\u0652').ToArray());
            var expected = new (string Key, int N, string Text)[]
            {
                ("items.count", 0, "لا عناصر"),
                ("items.count", 1, "عنصر واحد"),
                ("items.count", 2, "عنصران"),
                ("items.count", 3, "3 عناصر"),
                ("items.count", 10, "10 عناصر"),
                ("items.count", 11, "11 عنصرا"),
                ("items.count", 99, "99 عنصرا"),
                ("items.count", 100, "100 عنصر"),
                ("items.count", 101, "101 عنصر"),
                ("selected", 2, "محددان"),
                ("selected", 3, "3 محددين"),
                ("selected", 11, "11 محددا"),
                ("selected", 100, "100 محدد"),
            };
            var wrong = expected.Where(e => Bare(I18n.Count("ar", e.Key, e.N)) != e.Text).ToList();
            var accusative = I18n.Count("ar", "items.count", 11).Contains('\u064B') && I18n.Count("ar", "selected", 12).Contains('\u064B');
            var bands = string.Join("/", new[] { 0, 1, 2, 7, 11, 100 }.Select(I18n.CountBand));
            var detail = wrong.Count == 0
                ? $"{expected.Length} counts, bands {bands}, tanween on 11-99"
                : string.Join(" | ", wrong.Select(e => $"{e.N} {e.Key} -> {I18n.Count("ar", e.Key, e.N)}"));
            return (wrong.Count == 0 && accusative, detail);
        });

        Check("drop.add", () =>
        {
            var dir = Path.Combine(Path.GetTempPath(), "lb-drop-add");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            var paths = new List<string>();
            foreach (var name in new[] { "alpha.txt", "beta.txt", "gamma.txt" })
            {
                var p = Path.Combine(dir, name);
                File.WriteAllText(p, name);
                paths.Add(p);
            }
            var store = Store.CreateDefault();
            var page = store.Pages[0];
            var before = page.Items.Count;
            var added = DropOps.AddPaths(store, page.Id, paths, 2);
            var ok = added.Count == 3
                     && page.Items.Count == before + 3
                     && page.Items[2].Name == "alpha.txt" && page.Items[3].Name == "beta.txt" && page.Items[4].Name == "gamma.txt"
                     && page.Items[2].Target == paths[0] && page.Items[2].Kind == ItemKind.Doc;
            return (ok, $"{added.Count} added at slot 2, page {before} -> {page.Items.Count}");
        });

        Check("drop.duplicate", () =>
        {
            var dir = Path.Combine(Path.GetTempPath(), "lb-drop-dup");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            var p1 = Path.Combine(dir, "report.txt");
            File.WriteAllText(p1, "one");
            var store = Store.CreateDefault();
            var page = store.Pages[0];
            DropOps.AddPaths(store, page.Id, new[] { p1 }, 0);
            var again = DropOps.AddPaths(store, page.Id, new[] { p1 }, 1);
            var names = page.Items.Take(2).Select(i => i.Name).ToList();
            var ok = again.Count == 1 && names.Count == 2 && names[0] == "report.txt" && names[1] == "report (2).txt"
                     && page.Items[0].Target == page.Items[1].Target;
            return (ok, string.Join(" / ", names));
        });

        Check("drop.intoFolder", () =>
        {
            var root = Path.Combine(Path.GetTempPath(), "lb-drop-into");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            var src = Path.Combine(root, "src");
            var dest = Path.Combine(root, "dest");
            Directory.CreateDirectory(src);
            Directory.CreateDirectory(dest);
            var file = Path.Combine(src, "note.txt");
            File.WriteAllText(file, "x");
            var sub = Path.Combine(src, "folder");
            Directory.CreateDirectory(sub);
            File.WriteAllText(Path.Combine(sub, "inner.txt"), "y");
            var (moved, error) = DropOps.IntoFolder(new[] { file, sub }, dest, false);
            var ok = error.Length == 0 && moved == 2
                     && File.Exists(Path.Combine(dest, "note.txt"))
                     && File.Exists(Path.Combine(dest, "folder", "inner.txt"))
                     && !File.Exists(file) && !Directory.Exists(sub);
            return (ok, $"{moved} moved into the folder, error '{error}'");
        });

        Check("icon.folder", () =>
        {
            var dir = Path.Combine(Path.GetTempPath(), "launchboard-icon-check");
            Directory.CreateDirectory(dir);
            var report = LaunchBoard.Platform.IconCache.ProbeFolder(dir);
            if (!OperatingSystem.IsWindows()) return (report == "not Windows", "not Windows, the drawn glyph is used");
            return (report.Contains(" from image list "), report);
        });

        Check("pages.unlimited", () =>
        {
            var many = LayoutEngine.RowsFor(40, 7, 4);
            var few = LayoutEngine.RowsFor(3, 7, 4);
            return (many == 6 && few == 4, $"40 items over 7 columns -> {many} rows, 3 items -> {few}");
        });

        Check("tabs.mode", () =>
        {
            var store = Store.CreateDefault();
            return (store.Settings.TabMode == "wrap", "default " + store.Settings.TabMode);
        });

        Check("folder.move", () =>
        {
            var store = Store.CreateDefault();
            var page = store.Pages[0];
            var folder = new LauncherItem { Name = "\u0645\u062C\u0644\u062F", Kind = ItemKind.Folder, FolderMode = FolderOpen.Window };
            page.Items.Add(folder);
            var ids = page.Items.Take(2).Select(i => i.Id).ToList();
            var before = page.Items.Count;
            var moved = ItemOps.MoveIntoFolder(store, page.Id, ids, folder.Id);
            var ok = moved == 2 && folder.Children.Count == 2 && page.Items.Count == before - 2 && page.Items.Contains(folder);
            return (ok, $"{moved} moved in, folder holds {folder.Children.Count}, page {before} -> {page.Items.Count}");
        });

        Check("folder.look", () =>
        {
            var store = Store.CreateDefault();
            var folder = new LauncherItem
            {
                Name = "\u0627\u0633\u062A\u0648\u062F\u064A\u0648", Kind = ItemKind.Folder, FolderMode = FolderOpen.Window,
                FolderColor = "#A78BFA", FolderFont = "Tahoma", FolderTextColor = "#EAF0F7",
                FolderBackground = "bg.png", PinnedPosition = true
            };
            store.Pages[0].Items.Add(folder);
            var file = Path.Combine(Path.GetTempPath(), "lb-look.json");
            StoreIO.Save(store, file);
            var back = StoreIO.Load(file);
            var f = back.Pages[0].Items.FirstOrDefault(i => i.Id == folder.Id);
            var ok = f is not null && f.FolderColor == "#A78BFA" && f.FolderFont == "Tahoma"
                     && f.FolderTextColor == "#EAF0F7" && f.FolderBackground == "bg.png" && f.PinnedPosition
                     && f.FolderMode == FolderOpen.Window;
            return (ok, f is null ? "folder lost after save" : $"{f.FolderColor} {f.FolderFont} pinned={f.PinnedPosition}");
        });

        Check("export.settings", () =>
        {
            var store = Store.CreateDefault();
            store.Settings.Theme = "sand";
            store.Settings.TabMode = "single";
            store.Settings.Columns = 5;
            var file = Path.Combine(Path.GetTempPath(), "lb-settings.json");
            StoreIO.ExportSettings(store, file);
            var other = Store.CreateDefault();
            var ok = StoreIO.ImportSettings(other, file);
            var good = ok && other.Settings.Theme == "sand" && other.Settings.TabMode == "single" && other.Settings.Columns == 5;
            return (good, $"theme={other.Settings.Theme} tabs={other.Settings.TabMode} columns={other.Settings.Columns}");
        });

        Check("export.shortcuts", () =>
        {
            var store = Store.CreateDefault();
            store.Pages.Add(new Page { Name = "\u0645\u0634\u0631\u0648\u0639" });
            var file = Path.Combine(Path.GetTempPath(), "lb-shortcuts.json");
            StoreIO.ExportShortcuts(store, file);
            var other = Store.CreateDefault();
            var before = other.Pages.Count;
            var ok = StoreIO.ImportShortcuts(other, file);
            return (ok && other.Pages.Count == store.Pages.Count && other.Pages.Count != before,
                $"{other.Pages.Count} pages imported, was {before}");
        });

        Check("window.clamp", () =>
        {
            var r = WindowGeometry.Clamp(-900, 5000, 900, 700, 0, 0, 1920, 1040);
            var ok = r.X >= 0 && r.Y >= 0 && r.X + r.W <= 1920 && r.Y + r.H <= 1040;
            return (ok, $"off-screen window comes back at {r.X},{r.Y} {r.W}x{r.H}");
        });

        Check("search.all", () =>
        {
            var store = Store.CreateDefault();
            var folder = new LauncherItem { Name = "\u0623\u0631\u0634\u064A\u0641", Kind = ItemKind.Folder, FolderMode = FolderOpen.Window };
            folder.Children.Add(new LauncherItem { Name = "Zebra notes", Kind = ItemKind.Doc, Target = "z.txt" });
            store.Pages[1].Items.Add(folder);
            store.ActivePage = 0;
            var hits = SearchEngine.Search(store, "zebra");
            var ok = hits.Count > 0 && hits[0].Item.Name == "Zebra notes";
            return (ok, hits.Count == 0 ? "no hit" : $"{hits[0].Item.Name} on {hits[0].PageName} / {hits[0].Path}");
        });

        Check("i18n.direction", () =>
        {
            return (I18n.IsRtl("ar") && !I18n.IsRtl("en"), "ar -> rtl, en -> ltr");
        });

        var report = new System.Text.StringBuilder();
        report.AppendLine("LaunchBoard selftest");
        report.AppendLine(new string('-', 78));
        foreach (var r in rows)
            report.AppendLine($"{(r.Pass ? "PASS" : "FAIL")}  {r.Name,-22}  {r.Detail}");
        report.AppendLine(new string('-', 78));
        var passed = rows.Count(r => r.Pass);
        var ok = passed == rows.Count;
        report.AppendLine(ok ? $"SELFTEST PASS {passed}/{rows.Count}" : $"SELFTEST FAIL {rows.Count - passed}/{rows.Count}");

        var text = report.ToString();
        Console.Write(text);
        if (!string.IsNullOrWhiteSpace(outPath))
        {
            try { File.WriteAllText(outPath!, text, new System.Text.UTF8Encoding(false)); }
            catch (Exception ex) { Console.WriteLine("could not write " + outPath + ": " + ex.Message); }
        }
        return ok ? 0 : 1;
    }
}
