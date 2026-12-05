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
        }
        base.OnFrameworkInitializationCompleted();
    }
}
