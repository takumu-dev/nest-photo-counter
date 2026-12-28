using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.App;

internal sealed partial class PhotoCounterApp : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    [SuppressMessage(
        "Reliability", "CA2000:Dispose objects before losing scope", Justification = "The window releases the service.")]
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow(new AppService(AppService.DefaultDataFolder));
        }

        base.OnFrameworkInitializationCompleted();
    }
}
