using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using NestPhotoCounter.App;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>The screen "My work" in the main window.</summary>
public sealed class WorkWindowTests : WindowTest
{
    private const string OtherCamera = "CAM02_SiteB";

    [AvaloniaFact]
    public async Task The_cameras_and_the_visits_show_with_their_number_of_finished_photos()
    {
        AddThreeVisits();
        Root.AddPhoto($"{Camera}/2026-06-14/IMG_0002.JPG", "2026:06:14 09:00:00");
        Root.AddPhoto($"{OtherCamera}/2026-06-14/a.jpg");
        await StartAsync();
        Assert.True(Find<Control>("WorkArea").IsEffectivelyVisible);
        Assert.Equal(
            [
                $"{Camera}: 0 of 4 finished",
                "2026-06-14: 0 of 2 finished",
                "2026-06-21: 0 of 1 finished",
                "2026-06-28: 0 of 1 finished",
                $"{OtherCamera}: 0 of 1 finished",
                "2026-06-14: 0 of 1 finished",
            ],
            Rows());
        Assert.Equal("0 of 5 finished", Text("AllWork"));
        Assert.Equal("Sample observer", Text("WorkObserver"));

        await OpenAsync(Camera);
        Assert.False(Find<Control>("WorkArea").IsEffectivelyVisible);
        await PressAsync(PhysicalKey.B, "2 of 4");
        await PressAsync(PhysicalKey.B, "3 of 4");
        Press(PhysicalKey.F2);
        await WaitForWorkAsync();

        Assert.Equal(
            [$"{Camera}: 2 of 4 finished", "2026-06-14: 2 of 2 finished", "2026-06-21: 0 of 1 finished"],
            Rows().Take(3));
        Assert.Equal("2 of 5 finished", Text("AllWork"));
        WorkRow[] rows = [.. Find<ListBox>("Work").Items.Cast<WorkRow>()];
        Assert.Equal([false, true, false, false, false, false], rows.Select(row => row.IsFinished));
    }

    [AvaloniaFact]
    public async Task A_camera_opens_at_its_first_photo_that_is_not_finished()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.B, "2 of 3");
        Press(PhysicalKey.F2);
        await WaitForWorkAsync();

        ClickRow(0);

        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        Assert.Equal(Camera, Find<ComboBox>("CameraFolders").SelectedItem);
        Assert.Null(Text("Hint"));
        // A key now counts, and does not move in the list.
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task A_visit_opens_at_its_first_photo_that_is_not_finished()
    {
        AddThreeVisits();
        Root.AddPhoto($"{Camera}/2026-06-21/IMG_0002.JPG", "2026:06:21 09:00:00");
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 4");
        await PressAsync(PhysicalKey.B, "3 of 4");
        await PressAsync(PhysicalKey.ArrowRight, "4 of 4");
        Press(PhysicalKey.F2);
        await WaitForWorkAsync();

        // The keyboard is sufficient: the visit of the photo before is selected.
        Assert.Equal("2026-06-28", Assert.IsType<WorkRow>(Find<ListBox>("Work").SelectedItem).Name);
        Press(PhysicalKey.ArrowUp, PhysicalKey.Enter);

        await WaitForAsync(() => Text("PhotoPosition") == "3 of 4");
        Assert.Equal("2026-06-21", Text("VisitFolder"));
    }

    [AvaloniaFact]
    public async Task The_keyboard_still_works_after_a_click_on_an_empty_place()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.F2);
        await WaitForWorkAsync();
        Point empty = Find<Control>("PhotoArea").TranslatePoint(new Point(4, 4), Window)!.Value;

        Window.MouseDown(empty, MouseButton.Left);
        Window.MouseUp(empty, MouseButton.Left);
        Press(PhysicalKey.ArrowDown);
        Window.MouseDown(empty, MouseButton.Left);
        Window.MouseUp(empty, MouseButton.Left);
        Press(PhysicalKey.Enter);

        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        Assert.Equal("2026-06-21", Text("VisitFolder"));
    }

    [AvaloniaFact]
    public async Task A_visit_and_a_camera_that_are_finished_open_at_their_first_photo_and_say_so()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.B, "2 of 3");
        await PressAsync(PhysicalKey.B, "3 of 3");
        Press(PhysicalKey.F2);
        await WaitForWorkAsync();
        ClickRow(2);
        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        Assert.Equal(Texts.VisitIsFinished, Text("Hint"));

        await PressAsync(PhysicalKey.ArrowRight, "3 of 3");
        Press(PhysicalKey.B);
        await WaitForSavedAsync();
        Press(PhysicalKey.F2);
        await WaitForWorkAsync();
        ClickRow(0);

        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3");
        Assert.Equal(Texts.AllAreFinished, Text("Hint"));
    }

    [AvaloniaFact]
    public async Task The_button_My_work_does_the_same_and_the_same_camera_can_open_again()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Click("MyWork");
        await WaitForWorkAsync();
        Assert.Null(Find<ComboBox>("CameraFolders").SelectedItem);
        Find<ComboBox>("CameraFolders").SelectedItem = Camera;

        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3");
    }

    [AvaloniaFact]
    public async Task A_change_that_is_not_saved_keeps_its_photo_on_the_screen()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        FullDisk.Set(Service, true);
        Press(PhysicalKey.Digit1);
        await WaitForAsync(IsNotSaved);

        Press(PhysicalKey.F2);
        await SettleAsync();

        Assert.Equal("1 of 3", Text("PhotoPosition"));
        Assert.True(IsNotSaved());
        FullDisk.Set(Service, false);
    }

    [AvaloniaFact]
    public async Task A_camera_folder_that_the_user_may_not_open_says_so_and_the_others_have_numbers()
    {
        AddThreeVisits();
        Root.AddPhoto($"{OtherCamera}/2026-06-14/a.jpg");
        Directory.CreateDirectory(Path.Combine(Root.Folder, "CAM03_SiteC"));
        Root.SetClosed($"{Camera}/2026-06-21", true);

        await StartAsync();

        Assert.Equal(
            [
                $"{Camera}: {Texts.FolderIsNotReadable}",
                $"{OtherCamera}: 0 of 1 finished",
                "2026-06-14: 0 of 1 finished",
                $"CAM03_SiteC: {Texts.FolderIsEmpty}",
            ],
            Rows());
    }

    [AvaloniaFact]
    public async Task An_error_of_the_database_is_not_an_error_of_the_disk_with_the_photos()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        SetReadsFail(true);

        Press(PhysicalKey.F2);

        await WaitForAsync(() => Text("Message")?.Contains("saved counts", StringComparison.Ordinal) == true);
        SetReadsFail(false);
    }

    [AvaloniaFact]
    public async Task A_camera_folder_without_its_saved_counts_does_not_open()
    {
        AddThreeVisits();
        await StartAsync();
        SetReadsFail(true);

        ClickRow(0);

        await WaitForAsync(() => Text("Message")?.Contains("saved counts", StringComparison.Ordinal) == true);
        Assert.Null(Text("PhotoPosition"));
        SetReadsFail(false);
    }

    [AvaloniaFact]
    public async Task The_user_knows_when_a_visit_folder_is_gone()
    {
        AddThreeVisits();
        await StartAsync();
        Directory.Delete(Path.Combine(Root.Folder, Camera, "2026-06-21"), recursive: true);

        ClickRow(2);

        await WaitForAsync(() => Text("PhotoPosition") == "1 of 2");
        Assert.Equal(Texts.VisitIsGone, Text("Hint"));
    }

    [AvaloniaFact]
    public async Task The_user_knows_about_photos_that_are_in_no_visit_folder()
    {
        // Without this, the numbers do not agree with a manual count of the camera folders.
        AddThreeVisits();
        Root.AddPhoto($"{Camera}/IMG_0009.JPG");
        Root.AddPhoto($"{OtherCamera}/IMG_0009.JPG");
        Root.AddPhoto($"{OtherCamera}/IMG_0010.JPG");

        await StartAsync();

        Assert.Equal(Texts.OutsideVisitFolders(3), Text("Notice"));
        Assert.True(Find<Control>("Notice").IsEffectivelyVisible);
        Assert.Equal("0 of 3 finished", Text("AllWork"));
    }

    private string[] Rows() =>
        [.. Find<ListBox>("Work").Items.Cast<WorkRow>().Select(row => $"{row.Name}: {row.Text}")];

    private Task WaitForWorkAsync() => WaitForAsync(() => Find<Control>("WorkArea").IsEffectivelyVisible);

    private void ClickRow(int index)
    {
        Window.UpdateLayout();
        Click(Find<ListBox>("Work").ContainerFromIndex(index)!);
    }
}
