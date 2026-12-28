using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.App;

[SuppressMessage(
    "Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "A window has no Dispose. It releases the model when it closes.")]
internal sealed partial class MainWindow : Window
{
    private readonly MainViewModel _model;

    public MainWindow(AppService service)
    {
        _model = new MainViewModel(service);
        InitializeComponent();
        DataContext = _model;
        string? version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3);
        Title = $"{Texts.AppName} {version}";
        // The window gets each key before the control that has the focus. Without this, Space also
        // presses a button.
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTextInput, RoutingStrategies.Tunnel);
        // A line is selected when the user clicks on it or goes to one of its boxes.
        Lines.AddHandler(PointerPressedEvent, OnLinePressed, RoutingStrategies.Tunnel);
        Lines.AddHandler(GotFocusEvent, OnLineTouched, RoutingStrategies.Bubble);
        // A long error message makes the list of lines smaller.
        LinesArea.SizeChanged += (_, _) => ShowSelectedLine();
    }

    /// <summary>Is complete when the saved counts are open, or when the window shows why not.</summary>
    public Task Started { get; private set; } = Task.CompletedTask;

    public async Task OpenPhotoRootAsync(string path)
    {
        await Started;
        await _model.OpenPhotoRootAsync(path);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        Started = _model.StartAsync();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel && !_model.Count.CanClose)
        {
            e.Cancel = true;
            FinishAndClose();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _model.Dispose();
        base.OnClosed(e);
    }

    private static char? SpeciesKey(Key key) => key switch
    {
        >= Key.A and <= Key.Z => (char)('A' + (key - Key.A)),
        >= Key.D1 and <= Key.D9 => (char)('1' + (key - Key.D1)),
        >= Key.NumPad1 and <= Key.NumPad9 => (char)('1' + (key - Key.NumPad1)),
        _ => null,
    };

    private static CountBox? KeyBox(Key key) => key switch
    {
        Key.A => CountBox.Adults,
        Key.C => CountBox.Chicks,
        Key.E => CountBox.Eggs,
        _ => null,
    };

    // The keys belong to the photo, except in a number box and in the open list of camera folders.
    private bool KeysArePhotoKeys() =>
        _model.HasPhotos && !CameraFolders.IsDropDownOpen && FocusManager?.GetFocusedElement() is not NumberBox;

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_model.HasPhotos && _model.IsBusy && !CameraFolders.IsDropDownOpen)
        {
            // The new photo is not visible yet. A count would go to a photo that the user did not see.
            e.Handled = true;
        }
        else if (KeysArePhotoKeys())
        {
            e.Handled = e.KeyModifiers switch
            {
                KeyModifiers.None => OnPhotoKey(e.Key),
                KeyModifiers.Shift => OnShiftKey(e.Key),
                _ => false,
            };
        }
        else if (e.Key == Key.Enter && FocusManager?.GetFocusedElement() is NumberBox)
        {
            PhotoArea.Focus();
            e.Handled = true;
        }
    }

    private bool OnPhotoKey(Key key)
    {
        switch (key)
        {
            case Key.Right or Key.Space:
                Move(1);
                return true;
            case Key.Left:
                Move(-1);
                return true;
            case Key.Delete:
                _model.Count.RemoveLine();
                return true;
            case Key.Tab:
                return FocusFirstBox();
            default:
                if (KeyBox(key) is { } box)
                {
                    _model.Count.AddOne(box);
                    return true;
                }

                if (_model.Count.Species.FirstOrDefault(one => one.Key == SpeciesKey(key)) is { } species)
                {
                    SelectSpecies(species);
                    return true;
                }

                return false;
        }
    }

    private bool OnShiftKey(Key key)
    {
        if (KeyBox(key) is not { } box)
        {
            return false;
        }

        _model.Count.RemoveOne(box);
        return true;
    }

    // Without this, a letter also searches in the list of camera folders, and opens another one.
    private void OnTextInput(object? sender, TextInputEventArgs e) =>
        e.Handled = KeysArePhotoKeys()
            || (_model.IsBusy && CameraFolders is { SelectedItem: not null, IsDropDownOpen: false });

    // The first box of the selected line, or of the first line. From there, Tab goes through all boxes.
    private bool FocusFirstBox()
    {
        Control? line = SelectedContainer() ?? Lines.GetRealizedContainers().FirstOrDefault();
        return line?.GetVisualDescendants().OfType<NumberBox>().FirstOrDefault()?.Focus(NavigationMethod.Tab) == true;
    }

    private void SelectSpecies(Species species)
    {
        _model.Count.SelectSpecies(species);
        ShowSelectedLine();
    }

    private void ShowSelectedLine()
    {
        // A new line has no position before the next layout of the window.
        UpdateLayout();
        SelectedContainer()?.BringIntoView();
    }

    private Control? SelectedContainer() =>
        Lines.GetRealizedContainers().FirstOrDefault(one => one.DataContext is LineViewModel { IsSelected: true });

    private async void Move(int step) => await _model.MoveAsync(step);

    private void OnLinePressed(object? sender, PointerPressedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<NumberBox>(includeSelf: true) is null)
        {
            GiveKeysToPhoto();
        }

        OnLineTouched(sender, e);
    }

    // After a click, a digit must not go to a box of another line that had the focus before.
    private void GiveKeysToPhoto() => PhotoArea.Focus();

    private void OnLineTouched(object? sender, RoutedEventArgs e)
    {
        if (e.Source is Control { DataContext: LineViewModel line })
        {
            _model.Count.Select(line);
        }
    }

    private async void FinishAndClose()
    {
        if (await _model.Count.FinishSavingAsync())
        {
            Close();
        }
        else
        {
            _model.Count.WarnBeforeClose();
        }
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

    private void OnSpecies(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: Species species })
        {
            GiveKeysToPhoto();
            SelectSpecies(species);
        }
    }

    private void OnAddOne(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: CountBox box })
        {
            GiveKeysToPhoto();
            _model.Count.AddOne(box);
        }
    }

    private void OnRemoveOne(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: CountBox box })
        {
            GiveKeysToPhoto();
            _model.Count.RemoveOne(box);
        }
    }

    private void OnRemoveLine(object? sender, RoutedEventArgs e)
    {
        GiveKeysToPhoto();
        _model.Count.RemoveLine();
    }

    private void OnPrevious(object? sender, RoutedEventArgs e) => Move(-1);

    private void OnNext(object? sender, RoutedEventArgs e) => Move(1);
}
