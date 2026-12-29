using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using NestPhotoCounter.App;
using NestPhotoCounter.Core;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>A test with the real window. The keys and the mouse go through the window.</summary>
public abstract class WindowTest : IAsyncDisposable
{
    protected const string Camera = "CAM01_SiteA";
    protected const string Stork = "White stork";
    protected const string Swan = "Mute swan";
    protected const string Osprey = "Osprey";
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

    /// <summary>Starts the app again, and confirms the name. The last photo then shows.</summary>
    private protected async Task RestartAndContinueAsync()
    {
        Restart();
        Window.Show();
        await Window.Started;
        Press(PhysicalKey.Enter);
        await WaitForAsync(() => Find<Image>("Picture").Source is not null);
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
            Assert.True(
                Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(20), "The window did not change in time.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>The lines on the screen: the name, and "_" for each empty box.</summary>
    private protected string[] Lines() =>
        [
            .. LineBorders().Select(border =>
            {
                string name = ((LineViewModel)border.DataContext!).Species.Name;
                IEnumerable<string> boxes = border.GetVisualDescendants().OfType<NumberBox>()
                    .Select(box => string.IsNullOrEmpty(box.Text) ? "_" : box.Text);
                return $"{name}: {string.Join(' ', boxes)}";
            }),
        ];

    private protected string? SelectedLine() =>
        LineBorders().SingleOrDefault(border => border.Classes.Contains("selected"))?.DataContext is LineViewModel line
            ? line.Species.Name
            : null;

    private protected void AssertSelectedLineIsVisible(string name)
    {
        Border line = Assert.Single(LineBorders(), border => border.Classes.Contains("selected"));
        Assert.Equal(name, ((LineViewModel)line.DataContext!).Species.Name);
        ScrollViewer area = Find<ScrollViewer>("LinesArea");
        double top = line.TranslatePoint(default, area)!.Value.Y;
        Assert.InRange(top, 0, area.Bounds.Height - line.Bounds.Height);
    }

    private protected Border[] LineBorders()
    {
        Window.UpdateLayout();
        return
        [
            .. Find<ItemsControl>("Lines").GetVisualDescendants().OfType<Border>()
                .Where(border => border.Classes.Contains("line")),
        ];
    }

    private protected Button SpeciesButton(string name)
    {
        // The buttons are not there before the next layout of the window.
        Window.UpdateLayout();
        return Find<ItemsControl>("SpeciesKeys").GetVisualDescendants().OfType<Button>()
            .Single(button => button.DataContext is Species species && species.Name == name);
    }

    private protected bool IsNotSaved() => Text("SaveState")?.StartsWith("Not saved", StringComparison.Ordinal) == true;

    private protected Task WaitForSavedAsync() => WaitForAsync(() => Text("SaveState") == Texts.Saved);

    /// <summary>Each save of a line stops in the middle of its transaction until the test releases it.</summary>
    private protected SemaphoreSlim HoldSaves()
    {
        SemaphoreSlim gate = new(0);
        SqliteConnection connection = Service.Store.Connection;
        connection.CreateFunction("hold", () => gate.Wait(TimeSpan.FromSeconds(20)));
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "CREATE TEMP TRIGGER hold AFTER INSERT ON main.species_line BEGIN SELECT hold(); END";
        command.ExecuteNonQuery();
        return gate;
    }

    /// <summary>Makes each read of a count fail. Call this only when the app does not save.</summary>
    private protected void SetReadsFail(bool fail)
    {
        using SqliteCommand command = Service.Store.Connection.CreateCommand();
        if (fail)
        {
            command.CommandText = "ALTER TABLE main.result RENAME TO other";
        }
        else
        {
            command.CommandText = "ALTER TABLE main.other RENAME TO result";
        }

        command.ExecuteNonQuery();
    }

    private protected void PressShift(PhysicalKey key)
    {
        Window.KeyPressQwerty(key, RawInputModifiers.Shift);
        Window.KeyReleaseQwerty(key, RawInputModifiers.Shift);
    }

    private protected void PressUndo()
    {
        Window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        Window.KeyReleaseQwerty(PhysicalKey.Z, RawInputModifiers.Control);
    }
}
