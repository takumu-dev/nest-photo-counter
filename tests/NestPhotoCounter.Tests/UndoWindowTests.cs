using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using NestPhotoCounter.App;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>Ctrl and Z in the main window.</summary>
public sealed class UndoWindowTests : WindowTest
{
    [AvaloniaFact]
    public async Task Ctrl_and_Z_undo_each_type_of_change()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A, PhysicalKey.Digit2, PhysicalKey.C);
        PressShift(PhysicalKey.C);
        Press(PhysicalKey.Digit1, PhysicalKey.Delete, PhysicalKey.M);
        Window.KeyTextInput("Note");
        Press(PhysicalKey.Enter, PhysicalKey.U, PhysicalKey.Enter);
        Assert.Equal(Texts.NotClear, Text("State"));

        PressUndo();
        Assert.Equal([$"{Swan}: _ 0 _"], Lines());
        Assert.Equal("Note", Find<TextBox>("Note").Text);
        PressUndo();
        Assert.Equal("", Find<TextBox>("Note").Text ?? "");
        // The line comes back at its place.
        PressUndo();
        Assert.Equal([$"{Stork}: 1 _ _", $"{Swan}: _ 0 _"], Lines());
        PressUndo();
        Assert.Equal([$"{Stork}: 1 _ _", $"{Swan}: _ 1 _"], Lines());
        PressUndo();
        // The box is empty again, and not 0.
        Assert.Equal([$"{Stork}: 1 _ _", $"{Swan}: _ _ _"], Lines());
        PressUndo();
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());

        // An undo is also a saved change.
        await WaitForSavedAsync();
        await RestartAndContinueAsync();
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
        // The changes of an earlier start stay.
        PressUndo();
        await WaitForAsync(() => Text("Hint") == Texts.NothingToUndo);
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task An_undo_in_an_earlier_photo_shows_that_photo()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        Press(PhysicalKey.B, PhysicalKey.Enter);
        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        await PressAsync(PhysicalKey.Space, "3 of 3");

        PressUndo();
        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3");
        await WaitForAsync(() => Lines().Length == 1);
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
        Assert.Equal(Texts.Counted, Text("State"));
        await WaitForSavedAsync();

        await RestartAndContinueAsync();
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task Two_fast_undos_do_not_mix_two_photos()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Press(PhysicalKey.Digit2);

        PressUndo();
        PressUndo();

        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3" && Lines() is ["White stork: _ _ _"]);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Assert.Empty(Lines());
    }

    [AvaloniaFact]
    public async Task An_undo_opens_another_camera_folder_and_another_photo_root()
    {
        AddThreeVisits();
        Root.AddPhoto("CAM02_SiteB/2026-06-14/a.jpg");
        using PhotoRoot other = new();
        other.AddPhoto("CAM03_SiteC/2026-06-14/a.jpg");
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        Press(PhysicalKey.U);
        Find<ComboBox>("CameraFolders").SelectedItem = "CAM02_SiteB";
        await WaitForAsync(() => Text("CameraFolder") == "CAM02_SiteB");
        Press(PhysicalKey.Digit1);
        await Window.OpenPhotoRootAsync(other.Folder);
        Find<ComboBox>("CameraFolders").SelectedItem = "CAM03_SiteC";
        await WaitForAsync(() => Text("CameraFolder") == "CAM03_SiteC");

        PressUndo();
        await WaitForAsync(() => Text("CameraFolder") == "CAM02_SiteB" && Lines().Length == 0);
        Assert.Equal("CAM02_SiteB", Find<ComboBox>("CameraFolders").SelectedItem);
        PressUndo();
        await WaitForAsync(() => Text("CameraFolder") == Camera && Text("State") == Texts.NotCounted);
        Assert.Equal("2 of 3", Text("PhotoPosition"));
        Assert.Equal(Camera, Find<ComboBox>("CameraFolders").SelectedItem);
        await SettleAsync();
        Assert.Equal("2 of 3", Text("PhotoPosition"));

        // The list still works after the undo.
        Find<ComboBox>("CameraFolders").SelectedItem = "CAM02_SiteB";
        await WaitForAsync(() => Text("CameraFolder") == "CAM02_SiteB");
        Assert.Empty(Lines());
    }

    [AvaloniaFact]
    public async Task An_undo_of_a_photo_that_is_gone_changes_nothing_and_works_later()
    {
        AddThreeVisits();
        Root.AddPhoto("CAM02_SiteB/2026-06-14/a.jpg");
        await OpenAsync(Camera);
        Press(PhysicalKey.U);
        Find<ComboBox>("CameraFolders").SelectedItem = "CAM02_SiteB";
        await WaitForAsync(() => Text("CameraFolder") == "CAM02_SiteB");
        string folder = Path.Combine(Root.Folder, Camera);
        Directory.Move(folder, $"{folder}-gone");

        PressUndo();
        await WaitForAsync(() => Text("Message")?.Contains("disk is connected", StringComparison.Ordinal) == true);

        // The app opens the photo itself when it is back.
        Directory.Move($"{folder}-gone", folder);
        await WaitForAsync(() => Text("CameraFolder") == Camera);
        Assert.Equal(Texts.NotClear, Text("State"));
        PressUndo();
        await WaitForAsync(() => Text("State") == Texts.NotCounted);
    }

    [AvaloniaFact]
    public async Task An_undo_of_one_photo_that_is_gone_opens_its_camera_folder_and_says_so()
    {
        AddThreeVisits();
        Root.AddPhoto("CAM02_SiteB/2026-06-14/a.jpg");
        await OpenAsync("CAM02_SiteB");
        Press(PhysicalKey.Digit1);
        Find<ComboBox>("CameraFolders").SelectedItem = Camera;
        await WaitForAsync(() => Text("CameraFolder") == Camera);
        Press(PhysicalKey.U);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        Press(PhysicalKey.U, PhysicalKey.Digit1);
        Find<ComboBox>("CameraFolders").SelectedItem = "CAM02_SiteB";
        await WaitForAsync(() => Text("CameraFolder") == "CAM02_SiteB");
        File.Delete(Path.Combine(Root.Folder, Camera, "2026-06-21", "IMG_0001.JPG"));

        PressUndo();
        // The first photo that is not finished.
        await WaitForAsync(() => Text("PhotoPosition") == "2 of 2");
        Assert.Equal(
            $"{Texts.UndoPhotoIsGone}\n{Texts.NotFinished("2026-06-14/a.jpg", [Stork])}", Text("Hint"));

        // The changes of the photo that is gone do not block the changes before them.
        PressUndo();
        await WaitForAsync(() => Text("PhotoPosition") == "1 of 2");
        Assert.Equal(Texts.NotCounted, Text("State"));
        PressUndo();
        await WaitForAsync(() => Text("CameraFolder") == "CAM02_SiteB" && Lines().Length == 0);
    }

    [AvaloniaFact]
    public async Task Without_the_disk_an_undo_changes_nothing()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        string folder = Path.Combine(Root.Folder, Camera);
        Directory.Move(folder, $"{folder}-gone");

        // The user does not see the photo.
        PressUndo();
        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3");
        await SettleAsync();
        Assert.Contains("disk is connected", Text("Message"), StringComparison.Ordinal);
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());

        Directory.Move($"{folder}-gone", folder);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        PressUndo();
        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3" && Lines() is [$"{Stork}: _ _ _"]);
    }

    [AvaloniaFact]
    public async Task An_undo_in_another_photo_also_says_which_photo_is_not_finished()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.Space, "2 of 3");
        Press(PhysicalKey.Digit1);
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Press(PhysicalKey.U);
        await PressAsync(PhysicalKey.Space, "2 of 3");

        PressUndo();
        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3" && Text("State") == Texts.NotCounted);

        Assert.Equal(Texts.NotFinished("2026-06-21/IMG_0001.JPG", [Stork]), Text("Hint"));
    }

    [AvaloniaFact]
    public async Task The_user_can_select_another_camera_folder_during_an_undo()
    {
        AddThreeVisits();
        Root.AddPhoto("CAM02_SiteB/2026-06-14/a.jpg");
        Root.AddPhoto("CAM03_SiteC/2026-06-14/a.jpg");
        await OpenAsync(Camera);
        Press(PhysicalKey.U);
        ComboBox cameras = Find<ComboBox>("CameraFolders");
        cameras.SelectedItem = "CAM02_SiteB";
        await WaitForAsync(() => Text("CameraFolder") == "CAM02_SiteB");

        // The second undo waits, because the last changes are not saved yet.
        using SemaphoreSlim gate = HoldSaves();
        Press(PhysicalKey.Digit1);
        PressUndo();
        PressUndo();
        Assert.Equal("CAM02_SiteB", Text("CameraFolder"));
        cameras.SelectedItem = "CAM03_SiteC";
        gate.Release(1);
        await WaitForAsync(() => Text("CameraFolder") == "CAM03_SiteC");
        await SettleAsync();

        Assert.Equal("CAM03_SiteC", cameras.SelectedItem);
        Assert.Equal("CAM03_SiteC", Text("CameraFolder"));
    }

    [AvaloniaFact]
    public async Task Saved_shows_only_after_the_save_of_the_undo()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        using SemaphoreSlim gate = HoldSaves();
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        // The count is now the same as in the first save, but the number is still on its way to the disk.
        PressUndo();

        gate.Release(1);
        await SettleAsync();
        Assert.Equal(Texts.Saving, Text("SaveState"));
        gate.Release(2);
        await WaitForSavedAsync();
        Assert.Equal([$"{Stork}: _ _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task Typing_that_changes_nothing_in_the_end_is_not_a_change()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.U, PhysicalKey.M);
        Window.KeyTextInput("Fog");
        // In the note, this is the undo of the text box.
        PressUndo();
        Assert.Equal("", Find<TextBox>("Note").Text ?? "");
        // A new text after that is a new change.
        Window.KeyTextInput("Rain");
        Press(PhysicalKey.Enter);
        PressUndo();
        Assert.Equal("", Find<TextBox>("Note").Text ?? "");
        Assert.Equal(Texts.NotClear, Text("State"));
        PressUndo();
        Assert.Equal(Texts.NotCounted, Text("State"));

        Press(PhysicalKey.Digit1, PhysicalKey.Tab);
        Window.KeyTextInput("5");
        Press(PhysicalKey.Backspace, PhysicalKey.Enter);
        Assert.Equal([$"{Stork}: _ _ _"], Lines());
        PressUndo();
        Assert.Empty(Lines());
    }

    [AvaloniaFact]
    public async Task The_app_undoes_the_last_100_changes()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1);
        for (int times = 0; times < 105; times++)
        {
            Press(PhysicalKey.A);
        }

        for (int times = 0; times < 100; times++)
        {
            PressUndo();
        }

        Assert.Equal([$"{Stork}: 5 _ _"], Lines());
        Assert.Null(Text("Hint"));
        PressUndo();
        Assert.Equal([$"{Stork}: 5 _ _"], Lines());
        Assert.Equal(Texts.NothingToUndo, Text("Hint"));
    }

    [AvaloniaFact]
    public async Task Ctrl_and_Z_that_stay_down_undo_one_change()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A, PhysicalKey.A);

        for (int times = 0; times < 5; times++)
        {
            Window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        }

        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
        Window.KeyReleaseQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        PressUndo();
        Assert.Equal([$"{Stork}: _ _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task A_typed_number_is_one_change()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A, PhysicalKey.Tab);
        Window.KeyTextInput("1");
        Window.KeyTextInput("2");
        Press(PhysicalKey.Tab);
        Window.KeyTextInput("3");
        Assert.Equal([$"{Stork}: 12 3 _"], Lines());

        // This also works while a box has the focus.
        PressUndo();
        Assert.Equal([$"{Stork}: 12 _ _"], Lines());
        // A new number in the same box is a new change.
        Window.KeyTextInput("4");
        PressUndo();
        Assert.Equal([$"{Stork}: 12 _ _"], Lines());
        PressUndo();
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());

        // The user leaves the box and comes back.
        Press(PhysicalKey.Enter, PhysicalKey.Tab);
        Window.KeyTextInput("5");
        Press(PhysicalKey.Enter, PhysicalKey.Tab);
        Window.KeyTextInput("6");
        Press(PhysicalKey.Enter);
        PressUndo();
        Assert.Equal([$"{Stork}: 5 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task A_note_is_one_change()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.M);
        Window.KeyTextInput("One");
        Window.KeyTextInput(" two");
        Press(PhysicalKey.Enter, PhysicalKey.M);
        Window.KeyTextInput(" three");
        Press(PhysicalKey.Enter);
        string? all = Find<TextBox>("Note").Text;

        PressUndo();
        Assert.Contains("One two", all, StringComparison.Ordinal);
        Assert.Equal("One two", Find<TextBox>("Note").Text);
        PressUndo();
        Assert.Equal("", Find<TextBox>("Note").Text ?? "");
    }

    [AvaloniaFact]
    public async Task An_undo_after_a_full_disk_gives_the_saved_count_back()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        await WaitForSavedAsync();
        FullDisk.Set(Service, true);
        Press(PhysicalKey.A);
        await WaitForAsync(() => IsNotSaved());
        FullDisk.Set(Service, false);

        PressUndo();
        await WaitForSavedAsync();
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
        await PressAsync(PhysicalKey.Space, "2 of 3");
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
    }
}
