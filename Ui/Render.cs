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
