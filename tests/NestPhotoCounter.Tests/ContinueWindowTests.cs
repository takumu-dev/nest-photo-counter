using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using NestPhotoCounter.App;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>The start of the app after an earlier use, and the wait for a disk that is gone.</summary>
public sealed class ContinueWindowTests : WindowTest
{
    [AvaloniaFact]
    public async Task The_app_opens_at_the_last_photo_after_the_user_confirms_the_name()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.B, "2 of 3");
        await PressAsync(PhysicalKey.ArrowRight, "3 of 3");
        await PressAsync(PhysicalKey.ArrowLeft, "2 of 3");
        Restart();

        await ShowAsync();
        Assert.True(Find<Control>("ContinueArea").IsEffectivelyVisible);
        Assert.Equal("Sample observer", Text("ContinueObserver"));
        Assert.Equal($"{Camera} / 2026-06-21 / IMG_0001.JPG", Text("ContinuePhoto"));
        Assert.Null(Find<Image>("Picture").Source);
        await SettleAsync();
        Assert.False(Find<Control>("PhotoPosition").IsEffectivelyVisible);

        Press(PhysicalKey.Enter);

        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        Assert.False(Find<Control>("ContinueArea").IsEffectivelyVisible);
        Assert.Equal("2026-06-21", Text("VisitFolder"));
        Assert.Equal(Camera, Find<ComboBox>("CameraFolders").SelectedItem);
        // The keys count immediately.
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        Assert.Equal([$"{Stork}: 1 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task The_photo_on_the_screen_is_always_the_saved_last_photo()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        foreach (string position in new[] { "2 of 3", "3 of 3" })
        {
            // No time between the photo and a hard stop: the database already has the photo.
            await PressAsync(PhysicalKey.ArrowRight, position);
            Assert.Equal(Text("VisitFolder"), LastVisitInDatabase());
        }
    }

    [AvaloniaFact]
    public async Task The_first_start_has_nothing_to_continue()
    {
        await ShowAsync();

        Assert.False(Find<Control>("ContinueArea").IsEffectivelyVisible);
        Assert.Equal(Texts.Start, Text("Message"));
    }

    [AvaloniaFact]
    public async Task The_user_can_open_another_photo_root_and_does_not_continue()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        using PhotoRoot other = new();
        other.AddPhoto("CAM03_SiteC/2026-06-14/a.jpg");
        Restart();
        await ShowAsync();

        await Window.OpenPhotoRootAsync(other.Folder);

        Assert.False(Find<Control>("ContinueArea").IsEffectivelyVisible);
        Assert.True(Find<Control>("WorkArea").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task The_app_continues_in_the_same_folders_at_another_place()
    {
        // After a restart, a USB disk can have another letter.
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Restart();
        string other = Root.Folder + " 2";
        Directory.Move(Root.Folder, other);
        await ShowAsync();
        Press(PhysicalKey.Enter);
        await WaitForAsync(() => Text("Message") == Texts.DiskIsGone(Root.Folder));

        await Window.OpenPhotoRootAsync(other);

        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        Assert.Equal(other, Text("PhotoRoot"));
    }

    [AvaloniaFact]
    public async Task The_visible_photo_shows_again_when_its_disk_has_another_letter()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        string other = Root.Folder + " E";
        Directory.Move(Root.Folder, other);

        await Window.OpenPhotoRootAsync(other);

        await WaitForAsync(() => Text("PhotoRoot") == other && Text("PhotoPosition") == "2 of 3");
    }

    [AvaloniaFact]
    public async Task My_work_does_not_forget_the_photo_when_its_disk_has_another_letter()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        string other = Root.Folder + " E";
        Directory.Move(Root.Folder, other);
        Press(PhysicalKey.F2);
        await WaitForAsync(() => Text("Message") == Texts.DiskIsGone(Root.Folder));

        await Window.OpenPhotoRootAsync(other);

        await WaitForAsync(() => Text("PhotoRoot") == other && Text("PhotoPosition") == "2 of 3");
    }

    [AvaloniaFact]
    public async Task Another_photo_root_shows_my_work_while_the_first_one_is_there()
    {
        AddThreeVisits();
        using PhotoRoot other = new();
        // The same names as on the first disk, for example on a copy.
        other.AddPhoto($"{Camera}/2026-06-14/IMG_0001.JPG");
        await OpenAsync(Camera);

        await Window.OpenPhotoRootAsync(other.Folder);

        Assert.True(Find<Control>("WorkArea").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task Undo_works_after_the_disk_has_another_letter()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Press(PhysicalKey.Digit2, PhysicalKey.C);
        await WaitForSavedAsync();
        string other = Root.Folder + " E";
        Directory.Move(Root.Folder, other);
        await Window.OpenPhotoRootAsync(other);
        await WaitForAsync(() => Text("PhotoRoot") == other && Text("PhotoPosition") == "2 of 3");

        PressUndo();
        await WaitForAsync(() => Lines() is ["Mute swan: _ _ _"]);
        PressUndo();
        await WaitForAsync(() => Lines() is []);
        PressUndo();

        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3" && Lines() is ["White stork: _ _ _"]);
        Assert.Equal(other, Text("PhotoRoot"));
    }

    [AvaloniaFact]
    public async Task A_click_confirms_the_name_too()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Restart();
        await ShowAsync();

        Click("Continue");

        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
    }

    [AvaloniaFact]
    public async Task A_last_photo_that_is_gone_does_not_stop_the_start()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.B, "2 of 3");
        await PressAsync(PhysicalKey.ArrowRight, "3 of 3");
        Restart();
        Directory.Delete(Path.Combine(Root.Folder, Camera, "2026-06-28"), recursive: true);
        await ShowAsync();

        Press(PhysicalKey.Enter);

        // The first photo that is not finished.
        await WaitForAsync(() => Text("PhotoPosition") == "2 of 2");
        Assert.Equal(Texts.LastPhotoIsGone, Text("Hint"));
    }

    [AvaloniaFact]
    public async Task The_app_waits_for_the_disk_at_the_start_and_then_continues()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Restart();
        SetDisk(isThere: false);
        await ShowAsync();
        Press(PhysicalKey.Enter);
        await WaitForAsync(() => Text("Message") == Texts.DiskIsGone(Root.Folder));

        SetDisk(isThere: true);

        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        Assert.Equal(Camera, Find<ComboBox>("CameraFolders").SelectedItem);
    }

    [AvaloniaFact]
    public async Task The_counts_stay_when_the_disk_is_gone_and_the_app_continues_when_it_is_back()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Press(PhysicalKey.Digit1, PhysicalKey.A);
        SetDisk(isThere: false);
        // The visible photo is in the memory, so the user can finish it.
        Press(PhysicalKey.A);
        await WaitForSavedAsync();

        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Assert.Equal(Texts.DiskIsGone(Root.Folder), Text("Message"));
        // Nobody can count or mark a photo that does not show.
        Press(PhysicalKey.U, PhysicalKey.Digit1);
        Assert.Equal(Texts.NotCounted, Text("State"));

        SetDisk(isThere: true);
        await WaitForAsync(() => Find<Image>("Picture").Source is not null);

        Assert.Equal("2 of 3", Text("PhotoPosition"));
        Assert.Null(Text("Message"));
        Press(PhysicalKey.Digit2, PhysicalKey.C);
        Assert.Equal([$"{Swan}: _ 1 _"], Lines());
        await PressAsync(PhysicalKey.ArrowLeft, "1 of 3");
        Assert.Equal([$"{Stork}: 2 _ _"], Lines());
    }

    [AvaloniaFact]
    public async Task My_work_and_a_camera_folder_wait_for_the_disk_too()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        SetDisk(isThere: false);
        Press(PhysicalKey.F2);
        await WaitForAsync(() => Text("Message") == Texts.DiskIsGone(Root.Folder));
        SetDisk(isThere: true);
        await WaitForAsync(() => Find<Control>("WorkArea").IsEffectivelyVisible);

        SetDisk(isThere: false);
        Find<ComboBox>("CameraFolders").SelectedItem = Camera;
        await WaitForAsync(() => Text("Message") == Texts.DiskIsGone(Root.Folder));
        SetDisk(isThere: true);

        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3");
        Assert.Equal(Camera, Find<ComboBox>("CameraFolders").SelectedItem);
    }

    [AvaloniaFact]
    public async Task The_wait_for_the_disk_ends_when_the_user_goes_to_another_photo_root()
    {
        AddThreeVisits();
        using PhotoRoot other = new();
        other.AddPhoto("CAM03_SiteC/2026-06-14/a.jpg");
        await OpenAsync(Camera);
        SetDisk(isThere: false);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        await Window.OpenPhotoRootAsync(other.Folder);

        SetDisk(isThere: true);
        // Longer than the time between two looks at the disk.
        await Task.Delay(1500, TestContext.Current.CancellationToken);

        Assert.Equal(other.Folder, Text("PhotoRoot"));
        Assert.True(Find<Control>("WorkArea").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task The_user_knows_when_the_app_cannot_save_the_last_photo()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Execute("CREATE TEMP TRIGGER stop BEFORE INSERT ON main.last_use BEGIN SELECT RAISE(FAIL, 'full'); END");

        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");

        Assert.Equal(Texts.LastPhotoIsNotSaved("SQLite Error 19: 'full'."), Text("Hint"));
        Assert.NotNull(Find<Image>("Picture").Source);
    }

    [AvaloniaFact]
    public async Task The_user_knows_when_there_is_no_copy_of_the_counts()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        await File.WriteAllTextAsync(
            Path.Combine(Root.DataFolder, "copies"), "", TestContext.Current.CancellationToken);
        Restart();
        await ShowAsync();

        // The message is on the start screen, during the count and on "My work".
        AssertNoCopyMessage();
        Press(PhysicalKey.Enter);
        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3");
        AssertNoCopyMessage();
        Press(PhysicalKey.F2);
        await WaitForAsync(() => Find<Control>("WorkArea").IsEffectivelyVisible);
        AssertNoCopyMessage();
    }

    private void AssertNoCopyMessage()
    {
        Window.UpdateLayout();
        TextBlock notice = Find<TextBlock>("Notice");
        Assert.StartsWith(Texts.NoCopy(""), notice.Text, StringComparison.Ordinal);
        Assert.Contains("Tell the data manager", notice.Text, StringComparison.Ordinal);
        Assert.True(notice.IsEffectivelyVisible);
        // The user sees it without a scroll.
        double bottom = notice.TranslatePoint(new Point(0, notice.Bounds.Height), Window)!.Value.Y;
        ScrollViewer panel = notice.FindAncestorOfType<ScrollViewer>()!;
        Assert.InRange(bottom, 0, panel.TranslatePoint(new Point(0, panel.Bounds.Height), Window)!.Value.Y);
    }

    private async Task ShowAsync()
    {
        Window.Show();
        await Window.Started;
    }

    private void SetDisk(bool isThere)
    {
        string away = Root.Folder + " away";
        Directory.Move(isThere ? away : Root.Folder, isThere ? Root.Folder : away);
    }

    private string LastVisitInDatabase()
    {
        using SqliteCommand command = Service.Store.Connection.CreateCommand();
        command.CommandText = "SELECT visit_folder FROM last_use";
        return (string)command.ExecuteScalar()!;
    }

    private void Execute(string sql)
    {
        using SqliteCommand command = Service.Store.Connection.CreateCommand();
#pragma warning disable CA2100 // The text comes from this test and not from a user.
        command.CommandText = sql;
#pragma warning restore CA2100
        command.ExecuteNonQuery();
    }
}
