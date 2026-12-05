using System.Linq;
using System;
using System.IO;
using Avalonia;
using Avalonia.Headless;

namespace LaunchBoard;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest")
            return Core.SelfTest.Run(args.Length > 1 ? args[1] : null);

        if (args.Length > 1 && args[0] == "--render")
        {
            AppBuilder.Configure<App>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                .SetupWithoutStarting();
            return Ui.Render.Run(args[1]);
        }

        if (args.Length > 0 && args[0] == "--dump")
        {
            var store = Core.StoreIO.Load(Core.StoreIO.DefaultPath());
            Console.WriteLine($"pages={store.Pages.Count} items={store.Pages.Sum(p => p.Items.Count)} lang={store.Settings.Language}");
            return 0;
        }

        if (args.Length > 0 && args[0] == "--smoke")
        {
            try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { }
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            return 0;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
