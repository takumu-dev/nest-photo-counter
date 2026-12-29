using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using NestPhotoCounter.Core;

namespace NestPhotoCounter.App;

[SuppressMessage(
    "Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "A window has no Dispose. It releases the model when it closes.")]
internal sealed partial class MainWindow : Window
{
    // At this size, one point of a camera photo is about one point of a small laptop screen.
    private const double LargerBy = 2.5;
    private const double Step = 0.25;

    private readonly MainViewModel _model;

    // The system repeats a key while it is down.
    private Key? _downKey;
    private bool _hasOpenedNote;

    // The app selects the camera folder of the visible photo itself.
    private bool _isSelectingCamera;
    private bool _isLarger;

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
        AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
        Deactivated += (_, _) => _downKey = null;
        AddHandler(TextInputEvent, OnTextInput, RoutingStrategies.Tunnel);
        // A line is selected when the user clicks on it or goes to one of its boxes.
        Lines.AddHandler(PointerPressedEvent, OnLinePressed, RoutingStrategies.Tunnel);
        Lines.AddHandler(GotFocusEvent, OnLineTouched, RoutingStrategies.Bubble);
        Lines.AddHandler(LostFocusEvent, (_, _) => _model.Count.EndTyping(), RoutingStrategies.Bubble);
        Note.LostFocus += (_, _) => _model.Count.EndTyping();
        // The text box has its own undo while the user types. Without this, it does not forget the photo
        // before if both notes have the same text.
        Note.GotFocus += (_, _) =>
        {
            Note.IsUndoEnabled = false;
            Note.IsUndoEnabled = true;
        };
        _model.PropertyChanged += (_, _) => OnModelChanged();
        PhotoArea.PointerMoved += OnPhotoPointerMoved;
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

    // The keys belong to the photo, except in a number box, in the note and in the open list of camera
    // folders.
    private bool KeysArePhotoKeys() =>
        _model.HasPhotos && !CameraFolders.IsDropDownOpen && FocusManager?.GetFocusedElement() is not TextBox;

    private void OnModelChanged()
    {
        // Each new photo shows complete, so that no bird at its side is missed.
        SetLarger(false);
        // While the app opens a folder, the list keeps the folder that the user selected.
        if (_model.HasPhotos || _model.Work is not null)
        {
            _isSelectingCamera = true;
            CameraFolders.SelectedItem = _model.Photo?.CameraFolder;
            _isSelectingCamera = false;
        }

        if (_model.Work is not null)
        {
            Work.SelectedItem = _model.FirstRow;
            GiveKeysToRow();
        }
    }

    private bool IsUndo(KeyEventArgs e) =>
        e is { Key: Key.Z, KeyModifiers: KeyModifiers.Control }
        && _model.HasPhotos && !CameraFolders.IsDropDownOpen && !Note.IsFocused;

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == _downKey)
        {
            _downKey = null;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        bool isRepeated = e.Key == _downKey;
        _downKey = e.Key;
        _hasOpenedNote &= isRepeated;
        if (_model.Count.Question is not null)
        {
            // The question waits for its answer.
            e.Handled = true;
            if (!isRepeated && e.Key is Key.Enter or Key.Escape)
            {
                Answer(e.Key == Key.Enter);
            }
        }
        else if (_model.HasPhotos && _model.IsBusy && !CameraFolders.IsDropDownOpen)
        {
            // The new photo is not visible yet. A count would go to a photo that the user did not see.
            e.Handled = true;
        }
        else if (isRepeated && (_hasOpenedNote || IsUndo(e) || (e.Key == Key.B && KeysArePhotoKeys())))
        {
            // One press marks one photo, or undoes one change. If not, a key that stays down changes many
            // photos that the user did not look at. The key that opens the note is not a text for it.
            e.Handled = true;
        }
        else if (e is { Key: Key.F2, KeyModifiers: KeyModifiers.None })
        {
            if (!isRepeated)
            {
                ShowWork();
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _model.LastPhoto is not null
            && FocusManager?.GetFocusedElement() is not Button)
        {
            ContinueAtLastPhoto();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && KeysAreWorkKeys() && Work.SelectedItem is WorkRow row)
        {
            Open(row);
            e.Handled = true;
        }
        else if (e.Key is Key.Up or Key.Down && KeysAreWorkKeys() && !Work.IsKeyboardFocusWithin)
        {
            Work.SelectedIndex = Math.Clamp(
                Work.SelectedIndex + (e.Key == Key.Up ? -1 : 1), 0, Work.ItemCount - 1);
            GiveKeysToRow();
            e.Handled = true;
        }
        else if (IsUndo(e))
        {
            UndoChange();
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
        else if (e is { Key: Key.Enter or Key.Escape, KeyModifiers: KeyModifiers.None }
            && FocusManager?.GetFocusedElement() is TextBox)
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
            case Key.B:
                Mark(PhotoState.NoBirds);
                return true;
            case Key.U:
                Mark(PhotoState.NotClear);
                return true;
            case Key.D:
                CopyFromPhotoBefore();
                return true;
            case Key.M:
                _hasOpenedNote = Note.Focus();
                Note.CaretIndex = Note.Text?.Length ?? 0;
                return true;
            case Key.N:
                MoveToNotFinished();
                return true;
            case Key.Z:
                SetLarger(!_isLarger);
                return true;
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
        if (key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            MovePart(key);
            return true;
        }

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

    private async void MoveToNotFinished() => await _model.MoveToNotFinishedAsync();

    private async void Mark(PhotoState state) => await _model.MarkAsync(state);

    private async void Answer(bool removeLines) => await _model.AnswerAsync(removeLines);

    private async void CopyFromPhotoBefore()
    {
        await _model.CopySpeciesAsync();
        ShowSelectedLine();
    }

    private async void UndoChange()
    {
        await _model.UndoAsync();
    }

    private async void ShowWork() => await _model.ShowWorkAsync();

    private async void ContinueAtLastPhoto() => await _model.ContinueAsync();

    // A click on an empty place takes the keyboard from the lines, but the user still sees a selected line.
    private bool KeysAreWorkKeys() =>
        _model.Work is not null && FocusManager?.GetFocusedElement() is not (Button or ComboBox);

    private void GiveKeysToRow()
    {
        Work.ScrollIntoView(Work.SelectedIndex);
        // A new line has no control before the next layout of the window.
        UpdateLayout();
        Work.ContainerFromIndex(Work.SelectedIndex)?.Focus();
    }

    private async void Open(WorkRow row)
    {
        GiveKeysToPhoto();
        await _model.OpenCameraFolderAsync(row.Camera, row.Visit);
    }

    private void SetLarger(bool isLarger)
    {
        _isLarger = isLarger && Picture.Source is not null;
        Picture.RenderTransform = _isLarger ? new ScaleTransform(LargerBy, LargerBy) : null;
        ShowPart(0.5, 0.5);
    }

    // This point of the photo stays at its place, and the photo grows around it. 0 is the left or the top
    // side, and 1 is the right or the bottom side.
    private void ShowPart(double x, double y)
    {
        Picture.RenderTransformOrigin =
            new RelativePoint(Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1), RelativeUnit.Relative);
        // A new origin alone does not draw the picture again.
        Picture.InvalidateVisual();
    }

    private void MovePart(Key key)
    {
        Point part = Picture.RenderTransformOrigin.Point;
        ShowPart(
            part.X + (key == Key.Right ? Step : key == Key.Left ? -Step : 0),
            part.Y + (key == Key.Down ? Step : key == Key.Up ? -Step : 0));
    }

    private void OnPhotoPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_isLarger)
        {
            // The bounds are those of the complete photo.
            Point pointer = e.GetPosition(PhotoArea) - Picture.Bounds.Position;
            ShowPart(pointer.X / Picture.Bounds.Width, pointer.Y / Picture.Bounds.Height);
        }
    }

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
        if (!_isSelectingCamera && CameraFolders.SelectedItem is string name)
        {
            if (!await _model.OpenCameraFolderAsync(name))
            {
                // The user can then select the same folder again.
                CameraFolders.SelectedItem = null;
            }
        }
    }

    private void OnContinue(object? sender, RoutedEventArgs e) => ContinueAtLastPhoto();

    private void OnMyWork(object? sender, RoutedEventArgs e) => ShowWork();

    private void OnWorkTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control { DataContext: WorkRow row })
        {
            Open(row);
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

    private void OnMark(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: PhotoState state })
        {
            GiveKeysToPhoto();
            Mark(state);
        }
    }

    private void OnRemoveLines(object? sender, RoutedEventArgs e) => Answer(removeLines: true);

    private void OnKeepLines(object? sender, RoutedEventArgs e) => Answer(removeLines: false);

    private void OnCopySpecies(object? sender, RoutedEventArgs e)
    {
        GiveKeysToPhoto();
        CopyFromPhotoBefore();
    }

    private void OnUndo(object? sender, RoutedEventArgs e)
    {
        GiveKeysToPhoto();
        UndoChange();
    }

    private void OnNextNotFinished(object? sender, RoutedEventArgs e)
    {
        GiveKeysToPhoto();
        MoveToNotFinished();
    }

    private void OnLarger(object? sender, RoutedEventArgs e)
    {
        GiveKeysToPhoto();
        SetLarger(!_isLarger);
    }

    private void OnPrevious(object? sender, RoutedEventArgs e) => Move(-1);

    private void OnNext(object? sender, RoutedEventArgs e) => Move(1);
}
