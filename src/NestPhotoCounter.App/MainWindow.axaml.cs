using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.App;

[SuppressMessage(
    "Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "A window has no Dispose. It releases the model when it closes.")]
internal sealed partial class MainWindow : Window
{
    private readonly MainViewModel _model = new(new AppService());

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _model;
        string? version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3);
        Title = $"{Texts.AppName} {version}";
        // The window gets each key before the control that has the focus. Without this, Space also
        // presses a button.
        AddHandler(KeyDownEvent, OnPhotoKey, RoutingStrategies.Tunnel);
    }

    public Task OpenPhotoRootAsync(string path) => _model.OpenPhotoRootAsync(path);

    protected override void OnClosed(EventArgs e)
    {
        _model.Dispose();
        base.OnClosed(e);
    }

    private async void OnPhotoKey(object? sender, KeyEventArgs e)
    {
        int step = e.Key switch
        {
            Key.Right or Key.Space => 1,
            Key.Left => -1,
            _ => 0,
        };
        if (step == 0 || e.KeyModifiers != KeyModifiers.None || !_model.HasPhotos || CameraFolders.IsDropDownOpen)
        {
            return;
        }

        e.Handled = true;
        await _model.MoveAsync(step);
    }

    private async void OnSelectPhotoRoot(object? sender, RoutedEventArgs e)
    {
        IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions { Title = Texts.SelectPhotoRootTitle });
        if (folders is [IStorageFolder folder] && folder.TryGetLocalPath() is { } path)
        {
            await OpenPhotoRootAsync(path);
        }
    }

    private async void OnCameraFolderSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (CameraFolders.SelectedItem is string name)
        {
            if (!await _model.OpenCameraFolderAsync(name))
            {
                // The user can then select the same folder again.
                CameraFolders.SelectedItem = null;
            }
        }
    }

    private async void OnPrevious(object? sender, RoutedEventArgs e) => await _model.MoveAsync(-1);

    private async void OnNext(object? sender, RoutedEventArgs e) => await _model.MoveAsync(1);
}
