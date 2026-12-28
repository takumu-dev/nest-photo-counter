using Avalonia;
using Avalonia.Headless;
using NestPhotoCounter.App;
using NestPhotoCounter.Tests;

[assembly: AvaloniaTestApplication(typeof(HeadlessApp))]

namespace NestPhotoCounter.Tests;

/// <summary>The real app without a screen. It draws with the same library as the real app.</summary>
internal static class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure<PhotoCounterApp>()
            .UseSkia()
            .UseHarfBuzz()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
