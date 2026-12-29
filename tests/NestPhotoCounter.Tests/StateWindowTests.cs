using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using NestPhotoCounter.App;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>States, notes and the copy of the species in the main window.</summary>
public sealed class StateWindowTests : WindowTest
{
    [AvaloniaFact]
    public async Task B_marks_no_birds_and_goes_to_the_next_photo()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Assert.Equal(Texts.NotCounted, Text("State"));

        await PressAsync(PhysicalKey.B, "2 of 3");
        Assert.Equal(Texts.NotCounted, Text("State"));
        await PressAsync(PhysicalKey.B, "3 of 3");
        // There is no next photo, and the state shows on the last one.
        Press(PhysicalKey.B);
        await WaitForSavedAsync();
        Assert.Equal("3 of 3", Text("PhotoPosition"));
        Assert.Equal(Texts.NoBirds, Text("State"));

        await RestartAndContinueAsync();
        Assert.Equal(Texts.NoBirds, Text("State"));
        Assert.Equal(Texts.Saved, Text("SaveState"));
        Assert.False(Find<TextBlock>("NoLines").IsVisible);
    }

    [AvaloniaFact]
    public async Task B_that_stays_down_marks_only_one_photo()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        // The system sends the key again and again while the user holds it, also after the next photo is visible.
        Window.KeyPressQwerty(PhysicalKey.B, RawInputModifiers.None);
        Window.KeyPressQwerty(PhysicalKey.B, RawInputModifiers.None);
        await WaitForAsync(() => Text("PhotoPosition") != "1 of 3");
        for (int times = 0; times < 4; times++)
        {
            Window.KeyPressQwerty(PhysicalKey.B, RawInputModifiers.None);
            await SettleAsync();
        }

        Assert.Equal("2 of 3", Text("PhotoPosition"));
        Assert.Equal(Texts.NotCounted, Text("State"));
        Window.KeyReleaseQwerty(PhysicalKey.B, RawInputModifiers.None);
        await PressAsync(PhysicalKey.B, "3 of 3");
    }

    [AvaloniaTheory]
    [InlineData(PhysicalKey.B)]
    [InlineData(PhysicalKey.U)]
    public async Task The_app_asks_before_it_removes_lines(PhysicalKey key)
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        Assert.Equal(Texts.Counted, Text("State"));

        Press(key);
        Assert.True(Find<Panel>("Question").IsVisible);
        // The question waits for its answer. No other key and no click on a button behind it has an effect.
        Press(PhysicalKey.A, PhysicalKey.Space, PhysicalKey.N, PhysicalKey.Delete, PhysicalKey.Digit2, PhysicalKey.Tab);
        PressUndo();
        Click("AddAdult");
        Click("Next");
        await SettleAsync();
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
        Assert.Equal("1 of 3", Text("PhotoPosition"));

        Press(PhysicalKey.Escape);
        Assert.False(Find<Panel>("Question").IsVisible);
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
        Assert.Equal(Texts.Counted, Text("State"));

        Press(key, PhysicalKey.Enter);
        string position = key == PhysicalKey.B ? "2 of 3" : "1 of 3";
        await WaitForAsync(() => Text("PhotoPosition") == position);
        await WaitForAsync(() => Lines().Length == 0);
        await RestartAndContinueAsync();
        if (key == PhysicalKey.B)
        {
            await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        }

        Assert.Empty(Lines());
        Assert.Equal(key == PhysicalKey.B ? Texts.NoBirds : Texts.NotClear, Text("State"));
    }

    [AvaloniaFact]
    public async Task U_marks_not_clear_and_a_species_key_ends_the_state()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Press(PhysicalKey.U);
        await WaitForSavedAsync();
        Assert.Equal(Texts.NotClear, Text("State"));
        Assert.Equal("1 of 3", Text("PhotoPosition"));

        Press(PhysicalKey.Digit1);
        Assert.Equal(Texts.LineIsEmpty, Text("State"));
        Press(PhysicalKey.A);
        Assert.Equal(Texts.Counted, Text("State"));
    }

    [AvaloniaFact]
    public async Task D_copies_the_species_with_empty_boxes()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit2, PhysicalKey.A, PhysicalKey.A, PhysicalKey.Digit1, PhysicalKey.E);
        await PressAsync(PhysicalKey.Space, "2 of 3");

        Press(PhysicalKey.D);
        await WaitForAsync(() => Lines().Length == 2);
        Assert.Equal([$"{Swan}: _ _ _", $"{Stork}: _ _ _"], Lines());
        Assert.Equal(Texts.LineIsEmpty, Text("State"));

        // The first line is selected, so that the user can count immediately.
        Press(PhysicalKey.A);
        Assert.Equal([$"{Swan}: 1 _ _", $"{Stork}: _ _ _"], Lines());
        Press(PhysicalKey.D);
        await WaitForAsync(() => Text("Hint") == Texts.CopyNeedsNoLines);
        Assert.Equal([$"{Swan}: 1 _ _", $"{Stork}: _ _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task D_says_when_there_is_nothing_to_copy()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Press(PhysicalKey.D);
        await WaitForAsync(() => Text("Hint") == Texts.NothingToCopy);
        await PressAsync(PhysicalKey.B, "2 of 3");
        Assert.Null(Text("Hint"));
        Press(PhysicalKey.D);
        await WaitForAsync(() => Text("Hint") == Texts.NothingToCopy);
        Assert.Empty(Lines());
    }

    [AvaloniaFact]
    public async Task The_app_says_that_a_photo_with_an_empty_line_is_not_finished_and_does_not_block()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A, PhysicalKey.Digit2, PhysicalKey.O);

        await PressAsync(PhysicalKey.Space, "2 of 3");

        Assert.Equal(Texts.NotFinished("2026-06-14/IMG_0001.JPG", [Swan, Osprey]), Text("Hint"));
        Assert.True(Find<TextBlock>("Hint").IsEffectivelyVisible);
        // An empty photo without a line gives no message. The user only looks at the photos.
        await PressAsync(PhysicalKey.Space, "3 of 3");
        Assert.Null(Text("Hint"));
        await PressAsync(PhysicalKey.ArrowLeft, "2 of 3");
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Press(PhysicalKey.Digit2, PhysicalKey.A, PhysicalKey.O, PhysicalKey.Delete);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        Assert.Null(Text("Hint"));
    }

    [AvaloniaFact]
    public async Task The_app_also_says_it_when_the_user_opens_another_camera_folder()
    {
        AddThreeVisits();
        Root.AddPhoto("CAM02_SiteB/2026-06-14/a.jpg");
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1);

        Find<ComboBox>("CameraFolders").SelectedItem = "CAM02_SiteB";
        await WaitForAsync(() => Text("CameraFolder") == "CAM02_SiteB");

        Assert.Equal(Texts.NotFinished("2026-06-14/IMG_0001.JPG", [Stork]), Text("Hint"));
    }

    [AvaloniaFact]
    public async Task The_app_also_says_it_when_the_user_opens_another_photo_root()
    {
        AddThreeVisits();
        using PhotoRoot other = new();
        other.AddPhoto("CAM03_SiteC/2026-06-14/a.jpg");
        other.AddPhoto("CAM03_SiteC/2026-06-14/b.jpg");
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1);

        await Window.OpenPhotoRootAsync(other.Folder);
        Find<ComboBox>("CameraFolders").SelectedItem = "CAM03_SiteC";
        await WaitForAsync(() => Text("CameraFolder") == "CAM03_SiteC");

        Assert.Equal(Texts.NotFinished("2026-06-14/IMG_0001.JPG", [Stork]), Text("Hint"));
        await PressAsync(PhysicalKey.Space, "2 of 2");
        Assert.Null(Text("Hint"));
    }

    [AvaloniaFact]
    public async Task N_goes_to_the_next_photo_that_is_not_finished()
    {
        for (int number = 1; number <= 5; number++)
        {
            Root.AddPhoto($"{Camera}/2026-06-14/{number}.jpg", $"2026:06:14 08:00:0{number}");
        }

        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.Space, "2 of 5");
        await PressAsync(PhysicalKey.B, "3 of 5");
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        await PressAsync(PhysicalKey.Space, "4 of 5");
        // Only a line without a number, so photo 4 is not finished.
        Press(PhysicalKey.Digit1);
        await PressAsync(PhysicalKey.Space, "5 of 5");
        Press(PhysicalKey.U);

        // After the last photo, the search continues at the first one.
        await PressAsync(PhysicalKey.N, "1 of 5");
        await PressAsync(PhysicalKey.N, "4 of 5");
        await PressAsync(PhysicalKey.N, "1 of 5");
        Press(PhysicalKey.U);
        await PressAsync(PhysicalKey.N, "4 of 5");
        Press(PhysicalKey.N);
        await WaitForAsync(() => Text("Hint") == Texts.OthersAreFinished);
        Press(PhysicalKey.Digit1, PhysicalKey.A, PhysicalKey.N);
        await WaitForAsync(() => Text("Hint") == Texts.AllAreFinished);
        Assert.Equal("4 of 5", Text("PhotoPosition"));
    }

    [AvaloniaFact]
    public async Task A_note_with_a_quote_a_line_end_and_Norwegian_letters_is_the_same_after_a_restart()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Press(PhysicalKey.M);
        Assert.Same(Find<TextBox>("Note"), Window.FocusManager!.GetFocusedElement());
        Window.KeyTextInput("\"Egg\" b1 æøå ÆØÅ");
        // In the note, the keys are only text.
        Press(PhysicalKey.B, PhysicalKey.Digit1, PhysicalKey.Space, PhysicalKey.ArrowRight, PhysicalKey.Delete);
        PressShift(PhysicalKey.Enter);
        Window.KeyTextInput("line 2");
        Press(PhysicalKey.Enter);
        Assert.Same(Find<Panel>("PhotoArea"), Window.FocusManager!.GetFocusedElement());
        Assert.Equal("1 of 3", Text("PhotoPosition"));
        // A note alone does not finish a photo.
        Assert.Equal(Texts.NotCounted, Text("State"));
        await WaitForSavedAsync();

        await RestartAndContinueAsync();
        Assert.Equal("\"Egg\" b1 æøå ÆØÅ\nline 2", Find<TextBox>("Note").Text);
        Assert.Equal(Texts.Saved, Text("SaveState"));
        await PressAsync(PhysicalKey.Space, "2 of 3");
        Assert.Equal("", Find<TextBox>("Note").Text ?? "");
    }

    [AvaloniaFact]
    public async Task Each_state_keeps_the_note()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.M);
        Window.KeyTextInput("Fog");
        Press(PhysicalKey.Escape, PhysicalKey.U, PhysicalKey.Enter);

        Assert.Equal(Texts.NotClear, Text("State"));
        Assert.Equal("Fog", Find<TextBox>("Note").Text);
        Press(PhysicalKey.Digit1);
        Assert.Equal("Fog", Find<TextBox>("Note").Text);
    }

    [AvaloniaFact]
    public async Task A_note_stops_at_500_characters_and_says_so()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.M);

        await Window.Clipboard!.SetTextAsync(new string('ø', 600));
        Window.KeyPressQwerty(PhysicalKey.V, RawInputModifiers.Control);
        await WaitForAsync(() => Find<TextBox>("Note").Text?.Length == 500);
        Window.KeyTextInput("x");
        Assert.Equal(new string('ø', 500), Find<TextBox>("Note").Text);
        Assert.Equal(Texts.NoteIsFull, Text("Hint"));
        await WaitForSavedAsync();

        await RestartAndContinueAsync();
        Assert.Equal(new string('ø', 500), Find<TextBox>("Note").Text);
    }

    [AvaloniaFact]
    public async Task The_undo_in_a_note_changes_only_what_the_user_typed_in_this_photo()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        Press(PhysicalKey.M);
        Window.KeyTextInput("Fog");
        Press(PhysicalKey.Enter);
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Press(PhysicalKey.M);
        Window.KeyTextInput("Fog");
        Press(PhysicalKey.Enter);

        // The text is the same, so the text box does not see that it is the note of another photo.
        await PressAsync(PhysicalKey.Space, "2 of 3");
        Press(PhysicalKey.M);
        PressUndo();
        Assert.Equal("Fog", Find<TextBox>("Note").Text);

        PressShift(PhysicalKey.Enter);
        PressUndo();
        Assert.Equal("Fog", Find<TextBox>("Note").Text);
    }

    [AvaloniaFact]
    public async Task A_damaged_photo_can_be_not_clear_with_a_note_but_has_no_counts()
    {
        Root.Add($"{Camera}/2026-06-14/a.jpg", "This is not a photo."u8.ToArray());
        Root.AddPhoto($"{Camera}/2026-06-14/b.jpg");
        await OpenAsync(Camera);
        Assert.Equal(Texts.Damaged, Text("Message"));

        // The user did not see the photo, so they cannot say that there are no birds.
        Press(PhysicalKey.Digit1, PhysicalKey.A, PhysicalKey.D, PhysicalKey.B);
        await SettleAsync();
        Assert.Empty(Lines());
        Assert.Equal(Texts.NotCounted, Text("State"));
        Assert.Equal("1 of 2", Text("PhotoPosition"));
        Assert.False(Find<Button>("NoBirds").IsEffectivelyEnabled);
        Assert.False(Find<TextBlock>("NoLines").IsVisible);
        Assert.False(Find<Button>("CopySpecies").IsEffectivelyEnabled);

        Press(PhysicalKey.M);
        Window.KeyTextInput("Bad file");
        Press(PhysicalKey.Enter, PhysicalKey.U);
        await WaitForSavedAsync();
        Assert.Equal(Texts.NotClear, Text("State"));
        // The photo is finished, so only the other one remains.
        await PressAsync(PhysicalKey.N, "2 of 2");
        Press(PhysicalKey.N);
        await WaitForAsync(() => Text("Hint") == Texts.OthersAreFinished);

        Restart();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 2");
        Assert.Equal(Texts.NotClear, Text("State"));
        Assert.Equal("Bad file", Find<TextBox>("Note").Text);
    }

    [AvaloniaFact]
    public async Task A_photo_that_is_not_on_the_disk_cannot_get_a_state()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Directory.Delete(Path.Combine(Root.Folder, Camera, "2026-06-21"), recursive: true);
        await PressAsync(PhysicalKey.Space, "2 of 3");

        // The disk is possibly not connected. The photo itself can be good.
        Press(PhysicalKey.U, PhysicalKey.M);
        Window.KeyTextInput("x");

        Assert.Equal(Texts.NotCounted, Text("State"));
        Assert.False(Find<Button>("NotClear").IsEffectivelyEnabled);
        Assert.Equal("", Find<TextBox>("Note").Text ?? "");
        Assert.Null(Text("SaveState"));
    }

    [AvaloniaFact]
    public async Task A_photo_that_cannot_open_but_is_on_the_disk_can_be_not_clear()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        string file = Path.Combine(Root.Folder, Camera, "2026-06-21", "IMG_0001.JPG");
        using FileStream other = new(file, FileMode.Open, FileAccess.Read, FileShare.None);

        await PressAsync(PhysicalKey.Space, "2 of 3");
        Assert.Contains("its file is on the disk", Text("Message"), StringComparison.Ordinal);
        Press(PhysicalKey.Digit1, PhysicalKey.B, PhysicalKey.U);

        Assert.Equal(Texts.NotClear, Text("State"));
        Assert.Equal("2 of 3", Text("PhotoPosition"));
    }

    [AvaloniaTheory]
    [InlineData(PhysicalKey.N)]
    [InlineData(PhysicalKey.D)]
    public async Task The_app_says_that_it_cannot_read_the_counts(PhysicalKey key)
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        SetReadsFail(true);

        Press(key);
        await WaitForAsync(
            () => Text("Hint")?.Contains("cannot read the saved counts", StringComparison.Ordinal) == true);

        SetReadsFail(false);
        Assert.Equal("2 of 3", Text("PhotoPosition"));
        Assert.Empty(Lines());
        await PressAsync(PhysicalKey.N, "3 of 3");
    }

    [AvaloniaFact]
    public async Task Enter_that_stays_down_does_not_answer_the_question()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1);

        Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Click("NotClear");
        Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.True(Find<Panel>("Question").IsVisible);
        Assert.Equal([$"{Stork}: _ _ _"], Lines());

        Window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Press(PhysicalKey.Enter);
        Assert.Equal(Texts.NotClear, Text("State"));
    }

    [AvaloniaFact]
    public async Task M_that_stays_down_writes_no_text_in_the_note()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        // The system gives the text of a key only if the window did not use the key.
        List<bool> used = [];
        Window.AddHandler(
            InputElement.KeyDownEvent, (_, e) => used.Add(e.Handled), RoutingStrategies.Bubble, handledEventsToo: true);

        Window.KeyPressQwerty(PhysicalKey.M, RawInputModifiers.None);
        Window.KeyPressQwerty(PhysicalKey.M, RawInputModifiers.None);
        Window.KeyPressQwerty(PhysicalKey.M, RawInputModifiers.None);
        Assert.Equal([true, true, true], used);

        // The next M is text, also when it stays down.
        Window.KeyReleaseQwerty(PhysicalKey.M, RawInputModifiers.None);
        Window.KeyPressQwerty(PhysicalKey.M, RawInputModifiers.None);
        Window.KeyPressQwerty(PhysicalKey.M, RawInputModifiers.None);
        Assert.Equal([true, true, true, false, false], used);
    }

    [AvaloniaFact]
    public async Task B_works_again_after_the_user_was_in_another_window()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        // The other window gets the release of the key. The test system does not tell this window itself.
        Window.KeyPressQwerty(PhysicalKey.B, RawInputModifiers.None);
        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        object? deactivated = typeof(IWindowBaseImpl).GetProperty("Deactivated")!.GetValue(Window.PlatformImpl);
        Assert.IsType<Action>(deactivated)();

        await PressAsync(PhysicalKey.B, "3 of 3");
    }

    [AvaloniaFact]
    public async Task With_a_full_disk_no_birds_stays_on_the_photo()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        FullDisk.Set(Service, true);

        Press(PhysicalKey.B);
        await WaitForAsync(() => IsNotSaved());
        await SettleAsync();
        Assert.Equal("1 of 3", Text("PhotoPosition"));
        Assert.Equal(Texts.NoBirds, Text("State"));

        FullDisk.Set(Service, false);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Assert.Equal(Texts.NoBirds, Text("State"));
    }

    [AvaloniaFact]
    public async Task The_new_keys_have_no_effect_before_the_new_photo_is_visible()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        using SemaphoreSlim gate = HoldSaves();
        Press(PhysicalKey.Digit1);

        Press(PhysicalKey.ArrowRight);
        Press(PhysicalKey.B, PhysicalKey.U, PhysicalKey.D, PhysicalKey.N, PhysicalKey.M);
        Window.KeyTextInput("x");
        PressUndo();
        foreach (string button in (string[])["NoBirds", "NotClear", "CopySpecies", "NextNotFinished", "Undo"])
        {
            Click(button);
        }

        Assert.False(Find<Panel>("Question").IsVisible);
        gate.Release(1);
        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        await SettleAsync();
        Assert.Equal("2 of 3", Text("PhotoPosition"));
        Assert.Equal(Texts.NotCounted, Text("State"));
        Assert.Equal("", Find<TextBox>("Note").Text ?? "");
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Assert.Equal([$"{Stork}: _ _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task Each_new_action_is_possible_with_the_mouse()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Click(SpeciesButton(Stork));
        Click("AddAdult");
        Click("NoBirds");
        Click("KeepLines");
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
        Click("Next");
        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");

        Click("CopySpecies");
        await WaitForAsync(() => Lines().Length == 1);
        Click("Undo");
        await WaitForAsync(() => Lines().Length == 0);
        Click(Find<TextBox>("Note"));
        Window.KeyTextInput("Mouse");
        Click("NotClear");
        Assert.Equal(Texts.NotClear, Text("State"));
        // The keys go to the photo again, and not into the note.
        Assert.Same(Find<Panel>("PhotoArea"), Window.FocusManager!.GetFocusedElement());

        Click("NextNotFinished");
        await WaitForAsync(() => Text("PhotoPosition") == "3 of 3");
        Click(SpeciesButton(Swan));
        Click("NoBirds");
        Click("RemoveLines");
        await WaitForAsync(() => Text("State") == Texts.NoBirds);
        Assert.Empty(Lines());
        await PressAsync(PhysicalKey.ArrowLeft, "2 of 3");
        Assert.Equal("Mouse", Find<TextBox>("Note").Text);
    }

    [AvaloniaFact]
    public async Task Z_makes_the_photo_larger_and_the_next_photo_is_complete_again()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Rect full = Shown();

        Press(PhysicalKey.Z);
        Rect middle = Shown();
        Assert.Equal(full.Width * 2.5, middle.Width, 1);
        Assert.Equal(full.Center.X, middle.Center.X, 1);

        // With the mouse at a corner of the photo, this corner is visible.
        Window.MouseMove(Find<Panel>("PhotoArea").TranslatePoint(full.TopLeft, Window)!.Value + new Vector(1, 1));
        Assert.Equal(full.Left, Shown().Left, 5.0);
        Assert.Equal(full.Top, Shown().Top, 5.0);
        // With the keyboard, Shift and an arrow key move the visible part.
        for (int times = 0; times < 5; times++)
        {
            PressShift(PhysicalKey.ArrowRight);
            PressShift(PhysicalKey.ArrowDown);
        }

        Assert.Equal(full.Right, Shown().Right, 1);
        Assert.Equal(full.Bottom, Shown().Bottom, 1);
        PressShift(PhysicalKey.ArrowUp);
        Assert.True(Shown().Bottom > full.Bottom + 1);
        Assert.Equal("1 of 3", Text("PhotoPosition"));

        Press(PhysicalKey.Z);
        Assert.Equal(full, Shown());
        Click("Larger");
        Assert.True(Shown().Width > full.Width);
        // Birds at the side of the next photo must be visible.
        await PressAsync(PhysicalKey.Space, "2 of 3");
        Assert.Equal(full.Width, Shown().Width, 1);
    }

    [AvaloniaFact]
    public async Task The_window_draws_another_part_of_the_larger_photo_when_the_part_moves()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Z);
        byte[] middle = DrawnPhoto();
        Assert.Equal(middle, DrawnPhoto());

        PressShift(PhysicalKey.ArrowRight);
        byte[] right = DrawnPhoto();
        Assert.NotEqual(middle, right);

        Panel area = Find<Panel>("PhotoArea");
        Window.MouseMove(area.TranslatePoint(new Point(2, 2), Window)!.Value);
        Assert.NotEqual(right, DrawnPhoto());
    }

    [AvaloniaFact]
    public async Task All_buttons_are_visible_on_a_small_laptop_screen()
    {
        AddThreeVisits();
        Window.Height = 690;
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.Digit2);
        // A hint and a long note need the most space.
        Press(PhysicalKey.M);
        Window.KeyTextInput(string.Concat(Enumerable.Repeat("Long note. ", 45)));
        Press(PhysicalKey.Enter);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Press(PhysicalKey.D);
        await WaitForAsync(() => Text("Hint") is not null);
        Window.UpdateLayout();

        foreach (string name in (string[])
            [
                "Previous", "Next", "NextNotFinished", "NoBirds", "NotClear", "CopySpecies", "Undo", "RemoveLine",
                "AddAdult", "Larger",
            ])
        {
            Button button = Find<Button>(name);
            Assert.InRange(button.TranslatePoint(new(0, button.Bounds.Height), Window)!.Value.Y, 20, 690);
        }

        // One line of a species is about 40 high.
        Assert.True(Find<ScrollViewer>("LinesArea").Bounds.Height >= 80);
    }

    /// <summary>The pixels of the photo in the window.</summary>
    private byte[] DrawnPhoto()
    {
        Panel area = Find<Panel>("PhotoArea");
        PixelPoint start = PixelPoint.FromPoint(area.TranslatePoint(default, Window)!.Value, 1);
        using WriteableBitmap window = Window.CaptureRenderedFrame()!;
        using ILockedFramebuffer pixels = window.Lock();
        int width = (int)area.Bounds.Width * 4;
        byte[] photo = new byte[width * (int)area.Bounds.Height];
        for (int row = 0; row < (int)area.Bounds.Height; row++)
        {
            Marshal.Copy(
                pixels.Address + ((start.Y + row) * pixels.RowBytes) + (start.X * 4), photo, row * width, width);
        }

        return photo;
    }

    /// <summary>The place of the full picture in the photo area. A part of it can be outside.</summary>
    private Rect Shown()
    {
        Window.UpdateLayout();
        Image picture = Find<Image>("Picture");
        Panel area = Find<Panel>("PhotoArea");
        return new Rect(
            picture.TranslatePoint(default, area)!.Value,
            picture.TranslatePoint(new Point(picture.Bounds.Width, picture.Bounds.Height), area)!.Value);
    }
}
