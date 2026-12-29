using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using NestPhotoCounter.App;
using NestPhotoCounter.TestPhotos;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>The main window with real photos. The keys and the mouse go through the window.</summary>
public sealed class MainWindowTests : WindowTest
{
    [AvaloniaFact]
    public async Task The_first_photo_shows_with_its_folders_its_name_and_its_time()
    {
        AddThreeVisits();

        await OpenAsync(Camera);

        Assert.Equal(Camera, Text("CameraFolder"));
        Assert.Equal("2026-06-14", Text("VisitFolder"));
        Assert.Equal("IMG_0001.JPG", Text("FileName"));
        Assert.Equal("2026-06-14 08:00:00", Text("CameraTime"));
        Assert.Equal("1 of 3", Text("PhotoPosition"));
        Assert.NotNull(Find<Image>("Picture").Source);
    }

    [AvaloniaFact]
    public async Task Right_arrow_and_space_go_to_the_next_photo_and_left_arrow_goes_back()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Assert.Equal("2026-06-21", Text("VisitFolder"));
        await PressAsync(PhysicalKey.Space, "3 of 3");
        Assert.Equal("2026-06-28", Text("VisitFolder"));
        await PressAsync(PhysicalKey.ArrowLeft, "2 of 3");
        Assert.Equal("2026-06-21 08:00:00", Text("CameraTime"));
    }

    [AvaloniaFact]
    public async Task The_keys_stop_at_the_first_and_at_the_last_photo()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Press(PhysicalKey.ArrowLeft);
        await SettleAsync();
        Assert.Equal("1 of 3", Text("PhotoPosition"));

        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        await PressAsync(PhysicalKey.ArrowRight, "3 of 3");
        Press(PhysicalKey.ArrowRight);
        await SettleAsync();
        Assert.Equal("3 of 3", Text("PhotoPosition"));
    }

    [AvaloniaFact]
    public async Task A_key_before_the_new_photo_is_visible_is_ignored()
    {
        AddThreeVisits();
        // This photo needs more time than the two others.
        Root.Add(
            $"{Camera}/2026-06-28/IMG_0001.JPG", SamplePhoto.Make("large", "2026:06:28 08:00:00", width: 5000));
        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");

        Press(PhysicalKey.ArrowRight);
        Press(PhysicalKey.ArrowLeft);

        List<string?> seen = [];
        await WaitForAsync(() =>
        {
            seen.Add(Text("PhotoPosition"));
            return seen[^1] == "3 of 3";
        });
        Assert.DoesNotContain("1 of 3", seen);
    }

    [AvaloniaFact]
    public async Task The_buttons_do_the_same_and_space_then_makes_only_one_step()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Click("Next");
        await WaitForAsync(() => Text("PhotoPosition") == "2 of 3");
        Click("Previous");
        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3");
        // The button "Previous" has the focus now, and Space must not press it.
        await PressAsync(PhysicalKey.Space, "2 of 3");
        await SettleAsync();
        Assert.Equal("2 of 3", Text("PhotoPosition"));
    }

    [AvaloniaFact]
    public async Task A_damaged_photo_shows_a_message_and_the_next_photo_shows()
    {
        Root.AddPhoto($"{Camera}/2026-06-14/a.jpg");
        Root.Add($"{Camera}/2026-06-14/b.jpg", "This is not a photo."u8.ToArray());
        Root.AddPhoto($"{Camera}/2026-06-14/c.jpg");
        await OpenAsync(Camera);

        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Assert.Equal(Texts.Damaged, Text("Message"));
        Assert.Null(Find<Image>("Picture").Source);
        Assert.Equal("b.jpg", Text("FileName"));

        await PressAsync(PhysicalKey.ArrowRight, "3 of 3");
        Assert.Null(Text("Message"));
        Assert.NotNull(Find<Image>("Picture").Source);
    }

    [AvaloniaFact]
    public async Task A_photo_that_is_not_complete_shows_with_a_message()
    {
        byte[] photo = await File.ReadAllBytesAsync(
            Root.AddPhoto($"{Camera}/2026-06-14/a.jpg"), TestContext.Current.CancellationToken);
        Root.Add($"{Camera}/2026-06-14/b.jpg", photo[..(photo.Length / 2)]);
        await OpenAsync(Camera);
        Assert.Null(Text("Message"));

        await PressAsync(PhysicalKey.ArrowRight, "2 of 2");

        Assert.Equal(Texts.Incomplete, Text("Message"));
        WriteableBitmap picture = Assert.IsType<WriteableBitmap>(Find<Image>("Picture").Source);
        using (ILockedFramebuffer pixels = picture.Lock())
        {
            // If not, the desktop behind the window shows in the missing part.
            int lastPixel = Marshal.ReadInt32(pixels.Address, (pixels.RowBytes * pixels.Size.Height) - sizeof(int));
            Assert.Equal(0xFF, (lastPixel >> 24) & 0xFF);
        }

        // Only the bottom of the picture can be missing. There the message hides no birds.
        Window.UpdateLayout();
        Control message = Find<TextBlock>("Message");
        Control area = Find<Panel>("PhotoArea");
        Assert.True(message.TranslatePoint(default, area)!.Value.Y > area.Bounds.Height * 0.8);
    }

    [AvaloniaFact]
    public async Task A_photo_with_an_impossible_size_shows_a_message()
    {
        byte[] photo = await File.ReadAllBytesAsync(
            Root.AddPhoto($"{Camera}/2026-06-14/a.jpg"), TestContext.Current.CancellationToken);
        // The height and the width come after the start of the frame, its length and its precision.
        int frame = photo.AsSpan().IndexOf((ReadOnlySpan<byte>)[0xFF, 0xC0]);
        photo.AsSpan(frame + 5, 4).Fill(0x50);
        Root.Add($"{Camera}/2026-06-14/a.jpg", photo);

        await OpenAsync(Camera);

        Assert.Equal(Texts.Damaged, Text("Message"));
    }

    [AvaloniaFact]
    public async Task A_photo_that_is_gone_shows_a_message_and_the_app_continues()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Directory.Delete(Path.Combine(Root.Folder, Camera, "2026-06-21"), recursive: true);

        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
        Assert.Contains("disk is connected", Text("Message"), StringComparison.Ordinal);

        await PressAsync(PhysicalKey.ArrowRight, "3 of 3");
        Assert.Null(Text("Message"));
    }

    [AvaloniaFact]
    public async Task A_disk_that_is_gone_shows_a_message()
    {
        AddThreeVisits();
        await StartAsync();
        Directory.Delete(Root.Folder, recursive: true);

        Find<ComboBox>("CameraFolders").SelectedItem = Camera;
        await WaitForAsync(() => Text("Message") == Texts.DiskIsGone(Root.Folder));

        await Window.OpenPhotoRootAsync(Root.Folder);
        Assert.Equal(Texts.DiskIsGone(Root.Folder), Text("Message"));
        Assert.Equal(0, Find<ComboBox>("CameraFolders").ItemCount);
    }

    [AvaloniaFact]
    public async Task The_user_can_select_the_same_camera_again_after_an_error()
    {
        AddThreeVisits();
        await StartAsync();
        string camera = Path.Combine(Root.Folder, Camera);
        Directory.Move(camera, camera + "-gone");
        Find<ComboBox>("CameraFolders").SelectedItem = Camera;
        await WaitForAsync(() => Text("Message")?.Contains("disk is connected", StringComparison.Ordinal) == true);
        await WaitForAsync(() => Find<ComboBox>("CameraFolders").SelectedItem is null);

        Directory.Move(camera + "-gone", camera);
        Find<ComboBox>("CameraFolders").SelectedItem = Camera;

        await WaitForAsync(() => Text("PhotoPosition") == "1 of 3");
    }

    [AvaloniaFact]
    public async Task The_window_tells_when_the_app_cannot_read_a_photo()
    {
        AddThreeVisits();
        string locked = Root.AddPhoto($"{Camera}/b.jpg");
        locked = Root.AddPhoto($"{Camera}/2026-06-14/b.jpg");
        await using FileStream other = new(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await OpenAsync(Camera);

        Assert.Equal($"{Texts.OutsideVisitFolders(1)}\n\n{Texts.UnreadablePhotos(1)}", Text("Notice"));

        // "My work" does not read the photos.
        await Window.OpenPhotoRootAsync(Root.Folder);
        Assert.Equal(Texts.OutsideVisitFolders(1), Text("Notice"));
    }

    [AvaloniaFact]
    public async Task A_photo_without_a_time_says_so()
    {
        Root.AddPhoto($"{Camera}/2026-06-14/a.jpg");
        await OpenAsync(Camera);

        Assert.Equal(Texts.NoCameraTime, Text("CameraTime"));
    }

    [AvaloniaFact]
    public async Task The_window_tells_when_photos_are_in_no_visit_folder()
    {
        AddThreeVisits();
        await OpenAsync(Camera);
        Assert.Null(Text("Notice"));

        Root.AddPhoto("CAM02_SiteB/2026-06-14/a.jpg");
        Root.AddPhoto("CAM02_SiteB/b.jpg");
        await OpenAsync("CAM02_SiteB");
        Assert.Equal(Texts.OutsideVisitFolders(1), Text("Notice"));
    }

    [AvaloniaFact]
    public async Task Folders_without_photos_show_a_message()
    {
        await StartAsync();
        Assert.Equal(Texts.NoCameraFolders, Text("Message"));

        AddThreeVisits();
        Directory.CreateDirectory(Path.Combine(Root.Folder, "CAM02_SiteB"));
        await OpenAsync(Camera);
        Find<ComboBox>("CameraFolders").SelectedItem = "CAM02_SiteB";
        await WaitForAsync(() => Text("Message") == Texts.NoPhotos);
        Assert.Null(Find<Image>("Picture").Source);
        Assert.False(Find<Button>("Next").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task A_camera_folder_with_photos_only_outside_visit_folders_tells_the_user()
    {
        Root.AddPhoto($"{Camera}/a.jpg");
        await StartAsync();

        Find<ComboBox>("CameraFolders").SelectedItem = Camera;

        await WaitForAsync(() => Text("Message") == Texts.NoPhotos);
        Assert.Equal(Texts.OutsideVisitFolders(1), Text("Notice"));
        Assert.True(Find<TextBlock>("Notice").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task The_camera_folder_that_the_user_selected_last_shows()
    {
        // The first camera folder needs more time than the second one.
        Root.Add($"{Camera}/2026-06-14/a.jpg", SamplePhoto.Make("large", null, width: 5000));
        Root.AddPhoto("CAM02_SiteB/2026-06-14/a.jpg");
        await StartAsync();

        Find<ComboBox>("CameraFolders").SelectedItem = Camera;
        Find<ComboBox>("CameraFolders").SelectedItem = "CAM02_SiteB";

        await WaitForAsync(() => Text("CameraFolder") == "CAM02_SiteB");
        await Task.Delay(800, TestContext.Current.CancellationToken);
        Assert.Equal("CAM02_SiteB", Text("CameraFolder"));
    }

    [AvaloniaFact]
    public async Task The_keyboard_is_sufficient_to_select_a_camera_folder()
    {
        AddThreeVisits();
        await StartAsync();
        ComboBox cameras = Find<ComboBox>("CameraFolders");
        cameras.Focus();

        // Without photos on the screen, Space has its usual function.
        Press(PhysicalKey.Space);
        Assert.True(cameras.IsDropDownOpen);
        cameras.IsDropDownOpen = false;
        Press(PhysicalKey.ArrowDown);
        await WaitForAsync(() => Text("CameraFolder") == Camera);

        // The arrow keys and Space are for the open list and not for the photos.
        cameras.IsDropDownOpen = true;
        Press(PhysicalKey.ArrowRight);
        await SettleAsync();
        Assert.Equal("1 of 3", Text("PhotoPosition"));
        cameras.IsDropDownOpen = false;
        await PressAsync(PhysicalKey.ArrowRight, "2 of 3");
    }

    [AvaloniaFact]
    public async Task A_key_together_with_Ctrl_does_not_change_the_photo()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.Control);
        await SettleAsync();

        Assert.Equal("1 of 3", Text("PhotoPosition"));
    }

    [AvaloniaFact]
    public async Task The_window_shows_the_progress_while_it_reads_the_photos()
    {
        AddThreeVisits();
        Root.AddPhoto("CAM02_SiteB/2026-06-14/a.jpg");
        await StartAsync();
        List<string?> messages = [];
        Find<TextBlock>("Message").PropertyChanged += (_, _) => messages.Add(Text("Message"));

        Find<ComboBox>("CameraFolders").SelectedItem = Camera;
        await WaitForAsync(() => Text("CameraFolder") == Camera);

        Assert.Contains(Texts.Reading(3), messages);

        messages.Clear();
        Find<ComboBox>("CameraFolders").SelectedItem = "CAM02_SiteB";
        await WaitForAsync(() => Text("CameraFolder") == "CAM02_SiteB");
        Assert.Contains(Texts.Reading(1), messages);
    }

    [AvaloniaFact]
    public async Task A_folder_that_the_user_may_not_open_shows_a_message()
    {
        AddThreeVisits();
        Root.SetClosed($"{Camera}/2026-06-21", true);
        await StartAsync();

        Find<ComboBox>("CameraFolders").SelectedItem = Camera;

        await WaitForAsync(() => Text("Message")?.Contains("cannot read this", StringComparison.Ordinal) == true);
    }

    [AvaloniaFact]
    public async Task The_photo_has_60_percent_of_the_width_or_more_in_the_smallest_supported_window()
    {
        AddThreeVisits();
        await OpenAsync(Camera);

        Assert.InRange(Find<Panel>("PhotoArea").Bounds.Width / Window.Bounds.Width, 0.6, 1);
    }

    [AvaloniaFact]
    public async Task The_photo_files_do_not_change()
    {
        AddThreeVisits();
        Root.Add($"{Camera}/2026-06-28/b.jpg", "This is not a photo."u8.ToArray());
        SortedDictionary<string, string> before = Root.Fingerprints();

        await OpenAsync(Camera);
        await PressAsync(PhysicalKey.ArrowRight, "2 of 4");
        await PressAsync(PhysicalKey.ArrowRight, "3 of 4");
        await PressAsync(PhysicalKey.ArrowRight, "4 of 4");

        Assert.Equal(before, Root.Fingerprints());
    }
}
