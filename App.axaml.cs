using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Retalian.Views;

namespace Retalian;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;

            // macOS 通过系统的文件打开事件把双击/打开方式的文件传进来，而不是命令行参数
            if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
            {
                activatable.Activated += (_, e) =>
                {
                    if (e.Kind != ActivationKind.File || e is not FileActivatedEventArgs fileArgs) return;
                    foreach (var file in fileArgs.Files)
                    {
                        var path = file.TryGetLocalPath();
                        if (string.IsNullOrEmpty(path)) continue;
                        Dispatcher.UIThread.Post(() => window.OpenArchive(path));
                        break;
                    }
                };
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
