using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using LaunchBoard.Core;

namespace LaunchBoard.Ui;

/// <summary>
/// Renders the real windows offscreen to PNG so every picture in the build record comes from the
/// same UI code the exe runs, and can be looked at before anything is published.
/// </summary>
public static class Render
{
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

        void Shot(Window w, string name)
        {
            expected++;
            w.Show();
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(80);
            Dispatcher.UIThread.RunJobs();
            var frame = w.CaptureRenderedFrame();
            if (frame is null)
            {
                Console.WriteLine("RENDER FAIL " + name + " (no frame)");
                return;
            }
            var path = Path.Combine(outDir, name);
            frame.Save(path);
            var size = new FileInfo(path).Length;
            shots.Add(path);
            Console.WriteLine($"rendered {name} {frame.PixelSize.Width}x{frame.PixelSize.Height} {size} bytes");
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
