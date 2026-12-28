using Avalonia;

namespace NestPhotoCounter.App;

internal static class Program
{
    // Windows needs this attribute for the window that selects a folder.
    [STAThread]
    public static int Main(string[] args) => BuildApp().StartWithClassicDesktopLifetime(args);

    private static AppBuilder BuildApp() =>
        AppBuilder.Configure<PhotoCounterApp>().UsePlatformDetect().WithInterFont();
}
