using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using NestPhotoCounter.App;
using NestPhotoCounter.Core;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>A test with the real window. The keys and the mouse go through the window.</summary>
public abstract class WindowTest : IAsyncDisposable
{
    protected const string Camera = "CAM01_SiteA";
    private readonly List<AppService> _services = [];

    protected WindowTest() => Restart();

    private protected PhotoRoot Root { get; } = new();

    private protected MainWindow Window { get; private set; }

    private protected AppService Service => _services[^1];

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        // The window first saves the last change. With a full disk, only a second try closes it.
        for (int tries = 0; Window.IsVisible && tries < 500; tries++)
        {
            Window.Close();
            await Task.Delay(10);
        }

        _services.ForEach(service => service.Dispose());
        Root.Dispose();
    }

    /// <summary>Makes a new window with a new service, as a new start of the app does.</summary>
    [MemberNotNull(nameof(Window))]
    private protected void Restart()
    {
        Window?.Close();
        _services.Add(new AppService(Root.DataFolder));
        Window = new MainWindow(Service) { Width = 1366, Height = 768 };
    }

    private protected void AddThreeVisits()
    {
        Root.AddPhoto($"{Camera}/2026-06-28/IMG_0001.JPG", "2026:06:28 08:00:00");
        Root.AddPhoto($"{Camera}/2026-06-14/IMG_0001.JPG", "2026:06:14 08:00:00");
        Root.AddPhoto($"{Camera}/2026-06-21/IMG_0001.JPG", "2026:06:21 08:00:00");
    }

    private protected async Task StartAsync()
    {
        Window.Show();
        await Window.OpenPhotoRootAsync(Root.Folder);
    }

    private protected async Task OpenAsync(string camera)
    {
        await StartAsync();
        Find<ComboBox>("CameraFolders").SelectedItem = camera;
        await WaitForAsync(() => Text("CameraFolder") == camera);
    }

    private protected T Find<T>(string name)
        where T : Control =>
        Window.FindControl<T>(name) ?? throw new InvalidOperationException($"The window has no {name}.");

    private protected string? Text(string name) => Find<TextBlock>(name).Text;

    private protected void Press(params PhysicalKey[] keys)
    {
        foreach (PhysicalKey key in keys)
        {
            Window.KeyPressQwerty(key, RawInputModifiers.None);
            Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        }
    }

    private protected async Task PressAsync(PhysicalKey key, string position)
    {
        Press(key);
        await WaitForAsync(() => Text("PhotoPosition") == position);
    }

    private protected void Click(string button) => Click(Find<Button>(button));

    private protected void Click(Control target)
    {
        // A button that has just become visible has no position before the next layout of the window.
        Window.UpdateLayout();
        Point middle = target.TranslatePoint(
            new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), Window)!.Value;
        Window.MouseDown(middle, MouseButton.Left);
        Window.MouseUp(middle, MouseButton.Left);
    }

    /// <summary>Gives a wrong second action the time to show itself.</summary>
    private protected static Task SettleAsync() => Task.Delay(150, TestContext.Current.CancellationToken);

    private protected static async Task WaitForAsync(Func<bool> condition)
    {
        long start = Stopwatch.GetTimestamp();
        while (!condition())
        {
            Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(20), "The window did not change in time.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }
}
