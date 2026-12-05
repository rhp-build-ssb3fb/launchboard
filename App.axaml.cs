using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LaunchBoard.Core;
using LaunchBoard.Ui;

namespace LaunchBoard;

public class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var path = StoreIO.DefaultPath();
            var store = StoreIO.Load(path);
            var window = new MainWindow(store, path);
            desktop.MainWindow = window;
            Platform.Shell.Attach(window, store);

            var smoke = Environment.GetCommandLineArgs().Contains("--smoke");
            if (smoke)
            {
                Avalonia.Threading.DispatcherTimer.RunOnce(() =>
                {
                    Console.WriteLine($"SMOKE window={window.Width}x{window.Height} pages={store.Pages.Count} items={store.Pages.Sum(p => p.Items.Count)} tray={Platform.Shell.TrayOk} ({Platform.Shell.TrayNote})");
                    Console.WriteLine("SMOKE OK");
                    window.Close();
                    desktop.Shutdown(0);
                }, TimeSpan.FromSeconds(4));
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
