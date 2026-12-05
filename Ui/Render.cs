using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using SkiaSharp;
using LaunchBoard.Core;

namespace LaunchBoard.Ui;

/// <summary>
/// Renders the real windows offscreen to PNG so every picture in the build record comes from the
/// same UI code the exe runs, and can be looked at before anything is published.
/// </summary>
public static class Render
{
    /// <summary>Puts several rendered windows on one picture so the whole set can be judged at a glance.</summary>
    private static string? Stitch(List<string> paths, List<string> labels, string outPath, string title)
    {
        if (paths.Count == 0) return null;
        var images = new List<SKBitmap>();
        try
        {
            foreach (var path in paths)
            {
                var bmp = SKBitmap.Decode(path);
                if (bmp is not null) images.Add(bmp);
            }
            if (images.Count == 0) return null;

            const int pad = 14;
            const int labelHeight = 30;
            const int titleHeight = 34;
            var width = images.Sum(i => i.Width) + pad * (images.Count + 1);
            var height = images.Max(i => i.Height) + labelHeight + titleHeight + pad * 2;
            using var surface = SKSurface.Create(new SKImageInfo(width, height));
            var canvas = surface.Canvas;
            canvas.Clear(new SKColor(18, 20, 24));

            using var titleFace = SKTypeface.FromFamilyName("Segoe UI", SKFontStyleWeight.SemiBold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright) ?? SKTypeface.Default;
            using var bodyFace = SKTypeface.FromFamilyName("Segoe UI") ?? SKTypeface.Default;
            using var titlePaint = new SKPaint { Color = SKColors.White, IsAntialias = true, TextSize = 18, Typeface = titleFace };
            using var labelPaint = new SKPaint { Color = new SKColor(170, 182, 196), IsAntialias = true, TextSize = 15, Typeface = bodyFace };
            canvas.DrawText(title, pad, pad + 18, titlePaint);

            var x = pad;
            for (var i = 0; i < images.Count; i++)
            {
                canvas.DrawText(labels[i], x + 2, pad + titleHeight + 16, labelPaint);
                canvas.DrawBitmap(images[i], x, pad + titleHeight + labelHeight);
                x += images[i].Width + pad;
            }

            using var image = surface.Snapshot();
            using var data = image.Encode(SKEncodedImageFormat.Png, 92);
            using var stream = File.Create(outPath);
            data.SaveTo(stream);
            Console.WriteLine($"composed {Path.GetFileName(outPath)} {width}x{height} {new FileInfo(outPath).Length} bytes");
            return outPath;
        }
        catch (Exception ex)
        {
            Console.WriteLine("compose failed: " + ex.Message);
            return null;
        }
        finally
        {
            foreach (var b in images) b.Dispose();
        }
    }

    public static int Run(string outDir)
    {
        try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { }
        Directory.CreateDirectory(outDir);
        var dataDir = Path.Combine(Path.GetTempPath(), "launchboard-render");
        Directory.CreateDirectory(dataDir);
        var dataPath = Path.Combine(dataDir, "launchboard.json");
        if (File.Exists(dataPath)) File.Delete(dataPath);

        var shots = new List<string>();
        var expected = 0;

        string? Capture(Window w, string name)
        {
            w.Show();
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(80);
            Dispatcher.UIThread.RunJobs();
            var frame = w.CaptureRenderedFrame();
            if (frame is null)
            {
                Console.WriteLine("RENDER FAIL " + name + " (no frame)");
                return null;
            }
            var path = Path.Combine(outDir, name);
            frame.Save(path);
            var size = new FileInfo(path).Length;
            Console.WriteLine($"rendered {name} {frame.PixelSize.Width}x{frame.PixelSize.Height} {size} bytes");
            return path;
        }

        void Shot(Window w, string name)
        {
            var path = Capture(w, name);
            if (path is not null) { shots.Add(path); expected++; }
            w.Close();
        }

        var ar = new MainWindow(Store.CreateDefault(), dataPath);
        ar.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 1));
        Shot(ar, "launcher-ar-100.png");

        var ar16 = new MainWindow(Store.CreateDefault(), dataPath);
        ar16.ApplyRenderState(new RenderState(Scale: 1.6, Lang: "ar", Theme: "dark", PageIndex: 1));
        Shot(ar16, "launcher-ar-160.png");

        var en = new MainWindow(Store.CreateDefault(), dataPath);
        en.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "en", Theme: "light", PageIndex: 0));
        Shot(en, "launcher-en-light.png");

        var norm = new MainWindow(Store.CreateDefault(), dataPath);
        norm.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 1, SearchQuery: "مكتبه"));
        Shot(norm, "search-ar-normalized.png");

        var typo = new MainWindow(Store.CreateDefault(), dataPath);
        typo.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "en", Theme: "dark", PageIndex: 0, SearchQuery: "chrme"));
        Shot(typo, "search-en-typo.png");

        var multi = new MainWindow(Store.CreateDefault(), dataPath);
        multi.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0, Selected: new[] { 1, 2, 3 }, GhostCount: 3));
        Shot(multi, "multimove-ar.png");

        var settings = new SettingsWindow(Store.CreateDefault(), dataPath, true);
        Shot(settings, "settings-ar.png");

        var item = new ItemDialogWindow("ar", Store.CreateDefault().Pages[0].Items[0]);
        Shot(item, "item-dialog-ar.png");

        var dropDir = Path.Combine(Path.GetTempPath(), "launchboard-drop");
        if (Directory.Exists(dropDir)) Directory.Delete(dropDir, true);
        Directory.CreateDirectory(dropDir);
        var dropFiles = new List<string>();
        void DropFile(string name, string text)
        {
            var file = Path.Combine(dropDir, name);
            File.WriteAllText(file, text);
            dropFiles.Add(file);
        }
        DropFile("\u062A\u0642\u0631\u064A\u0631 \u0627\u0644\u0631\u0628\u0639 \u0627\u0644\u0631\u0627\u0628\u0639.pdf", "%PDF-1.4 sample");
        DropFile("meeting-notes.txt", "notes");
        var dropFolder = Path.Combine(dropDir, "\u0645\u0634\u0631\u0648\u0639 \u062C\u062F\u064A\u062F");
        Directory.CreateDirectory(dropFolder);
        dropFiles.Add(dropFolder);

        var preview = new MainWindow(Store.CreateDefault(), dataPath);
        preview.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0));
        preview.ShowDropPreview(3, dropFiles.Count);
        Shot(preview, "drop-preview-ar.png");

        var dropped = new MainWindow(Store.CreateDefault(), dataPath);
        dropped.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0));
        dropped.DropPathsAt(3, dropFiles);
        Shot(dropped, "drop-after-ar.png");

        var pinned = new MainWindow(Store.CreateDefault(), dataPath);
        pinned.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0, Pinned: true,
            Caption: "\u0645\u062B\u0628\u0651\u062A"));
        Shot(pinned, "pinned-ar.png");

        var grips = new MainWindow(Store.CreateDefault(), dataPath);
        grips.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0, ShowGrips: true,
            Caption: "\u062D\u0648\u0627\u0641 \u0627\u0644\u0633\u062D\u0628"));
        Shot(grips, "resize-grips-ar.png");

        var zoomed = new MainWindow(Store.CreateDefault(), dataPath);
        zoomed.ApplyRenderState(new RenderState(Scale: 1.35, Lang: "ar", Theme: "dark", PageIndex: 0,
            Caption: "135%"));
        Shot(zoomed, "zoom-ctrl-wheel-ar.png");

        var manyPages = Store.CreateDefault();
        for (var i = 0; i < 11; i++) manyPages.Pages.Add(new Page { Name = "\u0635\u0641\u062D\u0629 " + (i + 4) });
        var tabbed = new MainWindow(manyPages, dataPath);
        tabbed.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0));
        Shot(tabbed, "tabs-two-rows-ar.png");

        var folderStore = Store.CreateDefault();
        var folderItem = new LauncherItem
        {
            Name = "\u0645\u0634\u0631\u0648\u0639 \u0627\u0644\u062A\u0635\u0645\u064A\u0645",
            Kind = ItemKind.Folder,
            FolderMode = FolderOpen.Window,
            FolderColor = "#A78BFA",
            FolderTextColor = "#C7B4FF",
            FolderFont = "Tahoma"
        };
        var folderBackdrop = Path.Combine(Path.GetTempPath(), "launchboard-folder-backdrop.png");
        try
        {
            File.WriteAllBytes(folderBackdrop, Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAIAAABLbSncAAAAGUlEQVR4nGPMs1nxg+EXJmJh+MuAFQxOCQCdKRX5E25crgAAAABJRU5ErkJggg=="));
            folderItem.FolderBackground = folderBackdrop;
        }
        catch { }
        folderItem.Children.AddRange(new[]
        {
            new LauncherItem { Name = "\u0627\u0644\u0645\u0648\u0627\u0642\u0639", Kind = ItemKind.Url, Target = "https://example.com" },
            new LauncherItem { Name = "\u0627\u0644\u0645\u0644\u0641\u0627\u062A", Kind = ItemKind.Folder, Target = "C:\\Design" },
            new LauncherItem { Name = "Figma", Kind = ItemKind.App, Target = "C:\\Program Files\\Figma\\Figma.exe" },
            new LauncherItem { Name = "\u0645\u0644\u0627\u062D\u0638\u0627\u062A.txt", Kind = ItemKind.Doc, Target = "C:\\Design\\\u0645\u0644\u0627\u062D\u0638\u0627\u062A.txt" },
            new LauncherItem { Name = "Drive", Kind = ItemKind.Url, Target = "https://drive.google.com" }
        });
        var folderWin = new MainWindow(folderStore, dataPath, folderItem, null);
        folderWin.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0,
            Caption: "\u0645\u062C\u0644\u062F \u0628\u0644\u0648\u0646\u0647 \u0648\u062E\u0637\u0647"));
        Shot(folderWin, "folder-window-ar.png");

        // Counts across the Arabic bands: the two-item window shows the dual with no numeral, and the caption a
        // hundred dropped files produce shows the 100-and-up singular. Both strings come from I18n.Count.
        var countsWin = new MainWindow(Store.CreateDefault(), dataPath);
        countsWin.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0,
            Caption: I18n.Count("ar", "drop.added", 100)));
        Shot(countsWin, "counts-100-ar.png");

        // A page with far more items than the window shows: the grid scrolls, the footer stays put and the
        // count reads in the 100-and-up band.
        var manyStore = Store.CreateDefault();
        var manyPage = manyStore.Pages[0];
        while (manyPage.Items.Count < 100)
        {
            var n = manyPage.Items.Count + 1;
            manyPage.Items.Add(new LauncherItem { Name = "\u0645\u0644\u0641 " + n, Kind = ItemKind.Doc, Target = @"C:\Work\" + n + ".txt" });
        }
        var manyWin = new MainWindow(manyStore, dataPath);
        manyWin.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0,
            WindowWidth: 822, WindowHeight: 636));
        Shot(manyWin, "many-items-ar.png");

        var twoStore = Store.CreateDefault();
        var twoPage = twoStore.Pages[0];
        while (twoPage.Items.Count > 2) twoPage.Items.RemoveAt(twoPage.Items.Count - 1);
        var twoWin = new MainWindow(twoStore, dataPath);
        twoWin.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0,
            Selected: new[] { 0, 1 }));
        Shot(twoWin, "counts-two-ar.png");

        try
        {
            var exported = Store.CreateDefault();
            StoreIO.ExportSettings(exported, Path.Combine(outDir, "export-settings.json"));
            StoreIO.ExportShortcuts(exported, Path.Combine(outDir, "export-shortcuts.json"));
        }
        catch (Exception ex) { Console.WriteLine("export files failed: " + ex.Message); }

        var sizePaths = new List<string>();
        var sizeLabels = new List<string>();
        foreach (var size in new[] { ItemSize.Small, ItemSize.Medium, ItemSize.Large })
        {
            var w = new MainWindow(Store.CreateDefault(), dataPath);
            w.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: "dark", PageIndex: 0, Size: size));
            var path = Capture(w, "size-" + size.ToString().ToLowerInvariant() + ".png");
            w.Close();
            if (path is not null) { sizePaths.Add(path); sizeLabels.Add(size.ToString()); }
        }
        var sizesComposite = Stitch(sizePaths, sizeLabels, Path.Combine(outDir, "sizes-side-by-side.png"), "three item sizes");
        if (sizesComposite is not null) { shots.Add(sizesComposite); expected++; }
        foreach (var p in sizePaths) { try { File.Delete(p); } catch { } }

        var themePaths = new List<string>();
        var themeLabels = new List<string>();
        foreach (var theme in Palette.Names)
        {
            var w = new MainWindow(Store.CreateDefault(), dataPath);
            w.ApplyRenderState(new RenderState(Scale: 1.0, Lang: "ar", Theme: theme, PageIndex: 1));
            var path = Capture(w, "theme-" + theme + ".png");
            w.Close();
            if (path is not null) { themePaths.Add(path); themeLabels.Add(theme); }
        }
        var themesComposite = Stitch(themePaths, themeLabels, Path.Combine(outDir, "five-themes.png"), "five themes");
        if (themesComposite is not null) { shots.Add(themesComposite); expected++; }
        foreach (var p in themePaths) { try { File.Delete(p); } catch { } }

        File.WriteAllLines(Path.Combine(outDir, "screens.txt"), shots);
        if (shots.Count == expected)
        {
            Console.WriteLine($"SCREENS OK {shots.Count}");
            return 0;
        }
        Console.WriteLine($"SCREENS FAIL {shots.Count}/{expected}");
        return 3;
    }
}
