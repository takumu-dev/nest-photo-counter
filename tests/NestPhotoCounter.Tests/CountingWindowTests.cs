using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using NestPhotoCounter.App;
using NestPhotoCounter.Core;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>Counting in the main window, with the keys of section 5.3 of the specification.</summary>
public sealed class CountingWindowTests : WindowTest
{
    private const string Stork = "White stork";
    private const string Swan = "Mute swan";
    private const string Osprey = "Osprey";

    [AvaloniaFact]
    public async Task The_keys_count_several_species_and_the_counts_are_there_after_a_restart()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Press(PhysicalKey.Digit1, PhysicalKey.A, PhysicalKey.A, PhysicalKey.C);
        Press(PhysicalKey.O, PhysicalKey.E, PhysicalKey.E, PhysicalKey.E);
        Press(PhysicalKey.X, PhysicalKey.A);

        string[] lines = [$"{Stork}: 2 1 _", $"{Osprey}: _ _ 3", "Unknown bird: 1 _ _"];
        Assert.Equal(lines, Lines());
        await WaitForSavedAsync();

        Restart();
        await OpenAsync(Camera);
        Assert.Equal(lines, Lines());
        Assert.Equal(Texts.Saved, Text("SaveState"));
    }

    [AvaloniaFact]
    public async Task Each_photo_shows_its_own_count()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A);

        await PressAsync(PhysicalKey.Space, "2 of 3");
        Assert.Empty(Lines());
        Assert.True(Find<TextBlock>("NoLines").IsVisible);
        Press(PhysicalKey.Digit2, PhysicalKey.C);
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Assert.Equal([$"{Swan}: _ 1 _"], Lines());
    }

    [AvaloniaFact]
    public async Task The_key_of_a_species_with_a_line_selects_the_line()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Press(PhysicalKey.Digit1, PhysicalKey.Digit2);
        Assert.Equal(Swan, SelectedLine());
        Press(PhysicalKey.Digit1, PhysicalKey.E);

        Assert.Equal(Stork, SelectedLine());
        Assert.Equal([$"{Stork}: _ _ 1", $"{Swan}: _ _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task Shift_removes_one_and_never_makes_an_empty_box_0()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Press(PhysicalKey.Digit1, PhysicalKey.A, PhysicalKey.C, PhysicalKey.C);
        PressShift(PhysicalKey.A);
        PressShift(PhysicalKey.A);
        PressShift(PhysicalKey.C);
        PressShift(PhysicalKey.E);

        // The first box is 0, and the last one is empty.
        Assert.Equal([$"{Stork}: 0 1 _"], Lines());
    }

    [AvaloniaFact]
    public async Task Tab_goes_from_box_to_box_and_Enter_goes_back_to_the_keys()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.Digit2);

        Press(PhysicalKey.Tab);
        Window.KeyTextInput("12");
        Press(PhysicalKey.Tab);
        Window.KeyTextInput("0");
        Assert.Equal([$"{Stork}: _ _ _", $"{Swan}: 12 0 _"], Lines());

        // In a box, these keys do not count and do not change the photo.
        Press(PhysicalKey.A, PhysicalKey.Space, PhysicalKey.ArrowRight, PhysicalKey.Digit1);
        await SettleAsync();
        Assert.Equal("1 of 3", Text("PhotoPosition"));
        Assert.Equal([$"{Stork}: _ _ _", $"{Swan}: 12 0 _"], Lines());

        Press(PhysicalKey.Enter, PhysicalKey.A);
        Assert.Equal([$"{Stork}: _ _ _", $"{Swan}: 13 0 _"], Lines());
        await PressAsync(PhysicalKey.Space, "2 of 3");
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Assert.Equal([$"{Stork}: _ _ _", $"{Swan}: 13 0 _"], Lines());
    }

    [AvaloniaFact]
    public async Task Tab_after_the_last_box_of_a_line_goes_to_the_next_line_and_selects_it()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.Digit2, PhysicalKey.Digit1);

        Press(PhysicalKey.Tab, PhysicalKey.Tab, PhysicalKey.Tab, PhysicalKey.Tab);
        Window.KeyTextInput("5");

        Assert.Equal([$"{Stork}: _ _ _", $"{Swan}: 5 _ _"], Lines());
        Assert.Equal(Swan, SelectedLine());
    }

    [AvaloniaFact]
    public async Task An_empty_text_makes_the_box_empty()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A, PhysicalKey.Tab);
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());

        // Tab selects the full text, and in a box Delete removes the text and not the line.
        Press(PhysicalKey.Delete);
        await WaitForSavedAsync();

        Restart();
        await OpenAsync(Camera);
        Assert.Equal([$"{Stork}: _ _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task A_box_takes_only_a_number_from_0_to_9999()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.Tab);

        foreach (string text in (string[])["-", "a", ",", "1", ".", "2 3", "2", "3", "4", "5"])
        {
            Window.KeyTextInput(text);
        }

        Assert.Equal([$"{Stork}: 1234 _ _"], Lines());

        Press(PhysicalKey.Tab);
        Window.KeyTextInput("007");
        Press(PhysicalKey.Enter);
        Assert.Equal([$"{Stork}: 1234 7 _"], Lines());
    }

    [AvaloniaFact]
    public async Task The_clipboard_and_the_undo_of_a_text_do_not_change_a_box()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.Tab);
        Window.KeyTextInput("12");
        await Window.Clipboard!.SetTextAsync("abc");

        Window.KeyPressQwerty(PhysicalKey.V, RawInputModifiers.Control);
        Window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        await SettleAsync();

        Assert.Equal([$"{Stork}: 12 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task Delete_removes_the_selected_line_and_only_this_one()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A, PhysicalKey.Digit2, PhysicalKey.A, PhysicalKey.Digit1);

        // The second press has no line, so that a key that stays down does not remove all lines.
        Press(PhysicalKey.Delete, PhysicalKey.Delete, PhysicalKey.A);

        Assert.Equal([$"{Swan}: 1 _ _"], Lines());
        Assert.Null(SelectedLine());
    }

    [AvaloniaFact]
    public async Task Keys_without_a_function_do_nothing()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        PressShift(PhysicalKey.Digit1);
        PressShift(PhysicalKey.X);
        Press(PhysicalKey.Digit0, PhysicalKey.Q, PhysicalKey.A, PhysicalKey.Delete);
        Window.KeyPressQwerty(PhysicalKey.Digit1, RawInputModifiers.Control);
        Assert.Empty(Lines());

        Press(PhysicalKey.NumPad2);
        Window.KeyPressQwerty(PhysicalKey.A, RawInputModifiers.Control);
        Assert.Equal([$"{Swan}: _ _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task A_count_key_before_the_new_photo_is_visible_has_no_effect()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        // The app waits for these saves, so the next photo cannot become visible during the test.
        using SemaphoreSlim gate = HoldSaves();
        Press(PhysicalKey.Digit1, PhysicalKey.A);

        Press(PhysicalKey.ArrowRight);
        Press(PhysicalKey.A, PhysicalKey.Digit2, PhysicalKey.A, PhysicalKey.Delete, PhysicalKey.Tab);
        Click("AddAdult");
        Click(LineBorders()[0].GetVisualDescendants().OfType<NumberBox>().First());
        Window.KeyTextInput("9");
        Press(PhysicalKey.Backspace);
        Assert.Equal("1 of 3", Text("PhotoPosition"));
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());

        gate.Release(2);
        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        Assert.Empty(Lines());
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task The_user_cannot_count_a_photo_that_is_not_visible()
    {
        Root.Add($"{Camera}/2026-06-14/a.jpg", "This is not a photo."u8.ToArray());
        await OpenAsync(Camera);

        Press(PhysicalKey.Digit1, PhysicalKey.A);

        Assert.Empty(Lines());
        Assert.False(Find<Button>("AddAdult").IsEffectivelyEnabled);
    }

    [AvaloniaFact]
    public async Task Saved_shows_only_after_the_transaction_is_complete()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Assert.Null(Text("SaveState"));
        using SemaphoreSlim gate = HoldSaves();

        Press(PhysicalKey.Digit1, PhysicalKey.A);
        await SettleAsync();
        Assert.Equal(Texts.Saving, Text("SaveState"));
        // The new line is saved now, but the adult is not.
        gate.Release();
        await SettleAsync();
        Assert.Equal(Texts.Saving, Text("SaveState"));
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());

        // The next photo waits for the save.
        Press(PhysicalKey.Space);
        await SettleAsync();
        Assert.Equal("1 of 3", Text("PhotoPosition"));

        gate.Release();
        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task A_full_disk_shows_an_error_and_the_change_stays_on_the_screen()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        await WaitForSavedAsync();

        FullDisk.Set(Service, true);
        Press(PhysicalKey.A);
        await WaitForAsync(() => IsNotSaved());
        Press(PhysicalKey.Space);
        await WaitForAsync(() => IsNotSaved());
        Assert.Equal("1 of 3", Text("PhotoPosition"));
        Assert.Equal([$"{Stork}: 2 _ _"], Lines());

        // The other ways to leave the photo do not lose the change.
        Find<ComboBox>("CameraFolders").SelectedItem = null;
        Find<ComboBox>("CameraFolders").SelectedItem = Camera;
        await Window.OpenPhotoRootAsync(Root.Folder);
        await SettleAsync();
        Assert.Equal([$"{Stork}: 2 _ _"], Lines());

        // The user can continue to count, and with free space, the app saves all changes.
        Press(PhysicalKey.C);
        await WaitForAsync(() => IsNotSaved());
        FullDisk.Set(Service, false);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Assert.Equal([$"{Stork}: 2 1 _"], Lines());
        Assert.Equal(Texts.Saved, Text("SaveState"));
    }

    [AvaloniaFact]
    public async Task The_window_closes_only_after_the_last_change_is_saved()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        using SemaphoreSlim gate = HoldSaves();
        Press(PhysicalKey.Digit1, PhysicalKey.A);

        Window.Close();
        await SettleAsync();
        Assert.True(Window.IsVisible);
        gate.Release(2);
        await WaitForAsync(() => !Window.IsVisible);

        Restart();
        await OpenAsync(Camera);
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task With_a_full_disk_the_window_warns_before_it_closes()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        FullDisk.Set(Service, true);
        Press(PhysicalKey.Digit1);

        Window.Close();
        await WaitForAsync(() => Text("SaveState")?.Contains("is lost", StringComparison.Ordinal) == true);
        Assert.True(Window.IsVisible);

        // A new change needs a new warning.
        Press(PhysicalKey.A);
        await WaitForAsync(() => IsNotSaved());
        Window.Close();
        await WaitForAsync(() => Text("SaveState")?.Contains("is lost", StringComparison.Ordinal) == true);
        Assert.True(Window.IsVisible);

        Window.Close();
        await WaitForAsync(() => !Window.IsVisible);
    }

    [AvaloniaFact]
    public async Task The_selected_line_is_always_visible()
    {
        AddThreeVisits();
        // The height that a small laptop screen has for the content of the window.
        Window.Height = 690;
        await OpenAsync(Camera);

        Press(PhysicalKey.Digit1, PhysicalKey.Digit2, PhysicalKey.O, PhysicalKey.S);
        await WaitForSavedAsync();
        FullDisk.Set(Service, true);
        Press(PhysicalKey.X);
        AssertSelectedLineIsVisible("Unknown bird");

        // The error needs more space than "Saved", and the list gets smaller.
        await WaitForAsync(() => IsNotSaved());
        AssertSelectedLineIsVisible("Unknown bird");
        Press(PhysicalKey.Digit1);
        AssertSelectedLineIsVisible(Stork);
    }

    [AvaloniaFact]
    public async Task An_empty_box_shows_a_dash_and_the_bar_at_the_side_does_not_hide_a_box()
    {
        AddThreeVisits();
        Window.Height = 690;
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.Digit2, PhysicalKey.O, PhysicalKey.S, PhysicalKey.X);
        Window.UpdateLayout();

        NumberBox[] boxes = [.. Find<ItemsControl>("Lines").GetVisualDescendants().OfType<NumberBox>()];
        Assert.Equal(15, boxes.Length);
        Assert.All(boxes, box => Assert.Equal("–", box.PlaceholderText));
        ScrollViewer area = Find<ScrollViewer>("LinesArea");
        ScrollBar bar = area.GetVisualDescendants().OfType<ScrollBar>()
            .Single(one => one.TemplatedParent == area && one.Orientation == Orientation.Vertical);
        Assert.True(bar.IsVisible);
        Assert.All(boxes, box => Assert.True(Right(box) <= bar.TranslatePoint(default, Window)!.Value.X));

        double Right(NumberBox box) => box.TranslatePoint(new Point(box.Bounds.Width, 0), Window)!.Value.X;
    }

    [AvaloniaFact]
    public async Task All_actions_are_possible_with_the_mouse()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Click(SpeciesButton(Stork));
        Click("AddAdult");
        Click("AddChick");
        Click("AddChick");
        Click("RemoveChick");
        Click("AddEgg");
        Click("RemoveEgg");
        Click(SpeciesButton(Swan));
        Click("AddEgg");
        Click("RemoveAdult");
        Assert.Equal([$"{Stork}: 1 1 0", $"{Swan}: _ _ 1"], Lines());

        // A click on the name selects the line. The keys work after a click.
        Click(LineBorders()[0].GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == Stork));
        Assert.Equal(Stork, SelectedLine());
        Press(PhysicalKey.A);
        Assert.Equal([$"{Stork}: 2 1 0", $"{Swan}: _ _ 1"], Lines());

        // A click in a box selects its line, and the user can type a number.
        Click(LineBorders()[1].GetVisualDescendants().OfType<NumberBox>().First());
        Window.KeyTextInput("4");
        Assert.Equal(Swan, SelectedLine());
        Assert.Equal([$"{Stork}: 2 1 0", $"{Swan}: 4 _ 1"], Lines());

        Click("RemoveLine");
        Assert.Equal([$"{Stork}: 2 1 0"], Lines());
        // The box with the focus is gone, and the keys go to the photo again.
        await PressAsync(PhysicalKey.Space, "2 of 3");
    }

    [AvaloniaFact]
    public async Task After_a_click_the_keys_go_to_the_photo_and_not_to_the_box_from_before()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.Digit2);

        // A digit in the box of the swan would change the swan, but the user sees that the stork is selected.
        Action[] clicks =
        [
            () => Click(SpeciesButton(Stork)),
            () => Click(LineBorders()[0].GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == Stork)),
            () => Click("AddAdult"),
            () => Click("RemoveEgg"),
            () => Click("RemoveLine"),
        ];
        foreach (Action click in clicks)
        {
            Click(LineBorders()[1].GetVisualDescendants().OfType<NumberBox>().First());
            Assert.IsType<NumberBox>(Window.FocusManager!.GetFocusedElement());
            click();
            Assert.Same(Find<Panel>("PhotoArea"), Window.FocusManager!.GetFocusedElement());
        }
    }

    [AvaloniaFact]
    public async Task A_key_while_a_camera_folder_loads_does_not_open_another_one()
    {
        Root.AddPhoto($"{Camera}/2026-06-14/IMG_0001.JPG");
        Root.AddPhoto("CAM02_SiteB/2026-06-14/IMG_0001.JPG");
        await StartAsync();
        ComboBox folders = Find<ComboBox>("CameraFolders");
        folders.Focus();
        // Without a camera folder, a letter searches in the list.
        Window.KeyTextInput("c");
        Assert.Equal(Camera, folders.SelectedItem);
        folders.SelectedItem = "CAM02_SiteB";

        Window.KeyTextInput("c");

        await WaitForAsync(() => Text("CameraFolder") is not null);
        Assert.Equal("CAM02_SiteB", Text("CameraFolder"));
    }

    [AvaloniaFact]
    public async Task The_window_can_close_while_the_next_photo_opens()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        MainViewModel model = (MainViewModel)Window.DataContext!;

        // The end of the app can close the database a moment before the app reads the count of the next photo.
        Service.Dispose();
        Task move = model.MoveAsync(1);
        Window.Close();
        await move;
        Assert.False(Window.IsVisible);
    }

    [AvaloniaFact]
    public async Task The_letters_of_the_keys_do_not_select_another_camera_folder()
    {
        AddThreeVisits();
        Root.AddPhoto("ALFA_SiteB/2026-06-14/a.jpg");
        await OpenAsync(Camera);
        Find<ComboBox>("CameraFolders").Focus();

        Press(PhysicalKey.Digit1, PhysicalKey.A);
        Window.KeyTextInput("a");

        Assert.Equal(Camera, Find<ComboBox>("CameraFolders").SelectedItem);
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task A_photo_does_not_show_without_its_saved_count()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await using (SqliteCommand command = Service.Store.Connection.CreateCommand())
        {
            command.CommandText = "ALTER TABLE species_line RENAME TO gone";
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        // If the photo showed without lines, the user could replace a count that they do not see.
        Press(PhysicalKey.ArrowRight);
        await WaitForAsync(() => Text("Message")?.Contains("saved counts", StringComparison.Ordinal) == true);

        Assert.False(Find<Button>("Next").IsEffectivelyVisible);
        Press(PhysicalKey.Digit1);
        Assert.Empty(Lines());
    }

    [AvaloniaFact]
    public async Task The_window_always_shows_the_name_of_the_observer()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Assert.Equal(Service.Observer.Name, Text("Observer"));
        Assert.True(Find<TextBlock>("Observer").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task A_second_start_of_the_app_shows_a_message()
    {
        using AppService other = new(Root.DataFolder);
        Assert.Equal(DatabaseState.Ready, await other.OpenDatabaseAsync());

        Window.Show();
        await Window.Started;

        Assert.Equal(Texts.InUse, Text("Message"));
        Assert.False(Find<Button>("SelectPhotoRoot").IsEffectivelyEnabled);
        await Window.OpenPhotoRootAsync(Root.Folder);
        Assert.Equal(0, Find<ComboBox>("CameraFolders").ItemCount);
        Assert.Equal(Texts.InUse, Text("Message"));
    }

    [AvaloniaFact]
    public async Task A_database_that_the_app_cannot_use_shows_a_message()
    {
        Directory.CreateDirectory(Root.DataFolder);
        await File.WriteAllTextAsync(
            Service.Store.DatabaseFile,
            string.Concat(Enumerable.Repeat("This is not a database. ", 100)),
            TestContext.Current.CancellationToken);

        Window.Show();
        await Window.Started;
        Assert.Contains(Root.DataFolder, Text("Message"), StringComparison.Ordinal);
        Assert.False(Find<Button>("SelectPhotoRoot").IsEffectivelyEnabled);

        File.Delete(Service.Store.DatabaseFile);
        using (AppService newer = new(Root.DataFolder, TimeProvider.System, [.. Migrations.All, "SELECT 1"]))
        {
            await newer.OpenDatabaseAsync();
        }

        Restart();
        Window.Show();
        await Window.Started;
        Assert.Equal(Texts.NewerDatabase, Text("Message"));
    }

    /// <summary>The lines on the screen: the name, and "_" for each empty box.</summary>
    private string[] Lines() =>
        [
            .. LineBorders().Select(border =>
            {
                string name = ((LineViewModel)border.DataContext!).Species.Name;
                IEnumerable<string> boxes = border.GetVisualDescendants().OfType<NumberBox>()
                    .Select(box => string.IsNullOrEmpty(box.Text) ? "_" : box.Text);
                return $"{name}: {string.Join(' ', boxes)}";
            }),
        ];

    private string? SelectedLine() =>
        LineBorders().SingleOrDefault(border => border.Classes.Contains("selected"))?.DataContext is LineViewModel line
            ? line.Species.Name
            : null;

    private void AssertSelectedLineIsVisible(string name)
    {
        Border line = Assert.Single(LineBorders(), border => border.Classes.Contains("selected"));
        Assert.Equal(name, ((LineViewModel)line.DataContext!).Species.Name);
        ScrollViewer area = Find<ScrollViewer>("LinesArea");
        double top = line.TranslatePoint(default, area)!.Value.Y;
        Assert.InRange(top, 0, area.Bounds.Height - line.Bounds.Height);
    }

    private Border[] LineBorders()
    {
        Window.UpdateLayout();
        return
        [
            .. Find<ItemsControl>("Lines").GetVisualDescendants().OfType<Border>()
                .Where(border => border.Classes.Contains("line")),
        ];
    }

    private Button SpeciesButton(string name) =>
        Find<ItemsControl>("SpeciesKeys").GetVisualDescendants().OfType<Button>()
            .Single(button => button.DataContext is Species species && species.Name == name);

    private bool IsNotSaved() => Text("SaveState")?.StartsWith("Not saved", StringComparison.Ordinal) == true;

    private Task WaitForSavedAsync() => WaitForAsync(() => Text("SaveState") == Texts.Saved);

    /// <summary>Each save of a line stops in the middle of its transaction until the test releases it.</summary>
    private SemaphoreSlim HoldSaves()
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

    private void PressShift(PhysicalKey key)
    {
        Window.KeyPressQwerty(key, RawInputModifiers.Shift);
        Window.KeyReleaseQwerty(key, RawInputModifiers.Shift);
    }
}
