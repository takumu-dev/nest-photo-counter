using NestPhotoCounter.Core;
using NestPhotoCounter.TestPhotos;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>The app service with a real folder.</summary>
public sealed class CameraFolderTests : IDisposable
{
    private const string Camera = "CAM01_SiteA";
    private readonly PhotoRoot _root = new();
    private readonly AppService _service;

    public CameraFolderTests() => _service = new AppService(_root.DataFolder);

    public void Dispose()
    {
        _service.Dispose();
        _root.Dispose();
    }

    [Fact]
    public async Task The_camera_folders_are_the_visible_folders_below_the_photo_root()
    {
        _root.AddPhoto("CAM02_SiteB/2026-06-14/IMG_0001.JPG");
        _root.AddPhoto("CAM01_SiteA/2026-06-14/IMG_0001.JPG");
        _root.AddPhoto("IMG_0009.JPG");
        _root.AddPhoto(".trash/2026-06-14/IMG_0001.JPG");

        Assert.Equal(
            ["CAM01_SiteA", "CAM02_SiteB"],
            await _service.FindCameraFoldersAsync(_root.Folder, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("$RECYCLE.BIN")]
    [InlineData("System Volume Information")]
    public async Task Folders_that_Windows_makes_on_a_disk_are_not_camera_folders(string name)
    {
        // Only Windows sees that these folders are hidden.
        _root.AddPhoto($"{name}/2026-06-14/IMG_0001.JPG");
        _root.AddPhoto($"{Camera}/2026-06-14/IMG_0001.JPG");

        Assert.Equal(
            [Camera], await _service.FindCameraFoldersAsync(_root.Folder, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Photos_with_the_same_file_name_each_have_their_own_visit_folder()
    {
        _root.AddPhoto($"{Camera}/2026-06-28/IMG_0001.JPG", "2026:06:28 08:00:00");
        _root.AddPhoto($"{Camera}/2026-06-14/IMG_0001.JPG", "2026:06:14 08:00:00");
        _root.AddPhoto($"{Camera}/2026-06-21/IMG_0001.JPG", "2026:06:21 08:00:00");
        _root.AddPhoto("CAM02_SiteB/2026-06-14/IMG_0001.JPG", "2026:06:14 08:00:00");

        CameraFolder folder = await OpenAsync();

        Assert.Equal(["2026-06-14", "2026-06-21", "2026-06-28"], folder.Photos.Select(photo => photo.VisitFolder));
        Assert.All(folder.Photos, photo => Assert.Equal((Camera, "IMG_0001.JPG"), (photo.CameraFolder, photo.Path)));
        Assert.Equal(new DateTime(2026, 6, 14, 8, 0, 0), folder.Photos[0].CameraTime);
    }

    [Fact]
    public async Task The_order_is_the_camera_time_then_the_path_and_photos_without_a_time_are_last()
    {
        _root.AddPhoto($"{Camera}/2026-06-14/a.jpg");
        _root.AddPhoto($"{Camera}/2026-06-14/b.jpg", "2026:06:14 09:00:00");
        _root.AddPhoto($"{Camera}/2026-06-14/c.jpg", "2026:06:14 08:00:00");
        _root.AddPhoto($"{Camera}/2026-06-21/a.jpg", "2026:06:14 08:00:00");
        _root.AddPhoto($"{Camera}/2026-06-14/d.jpg", "0000:00:00 00:00:00");

        Assert.Equal(
            ["2026-06-14/c.jpg", "2026-06-21/a.jpg", "2026-06-14/b.jpg", "2026-06-14/a.jpg", "2026-06-14/d.jpg"],
            await PathsAsync());
    }

    [Fact]
    public async Task Photos_in_folders_below_a_visit_folder_are_a_part_of_the_visit()
    {
        _root.AddPhoto($"{Camera}/2026-06-14/100MEDIA/IMG_0001.JPG");
        _root.AddPhoto($"{Camera}/2026-06-14/101MEDIA/IMG_0001.jpeg");

        Assert.Equal(["2026-06-14/100MEDIA/IMG_0001.JPG", "2026-06-14/101MEDIA/IMG_0001.jpeg"], await PathsAsync());
    }

    [Fact]
    public async Task Hidden_files_hidden_folders_and_files_that_are_not_JPEG_are_ignored()
    {
        _root.AddPhoto($"{Camera}/2026-06-14/IMG_0001.JPG");
        _root.Add($"{Camera}/2026-06-14/notes.txt", [1]);
        _root.Add($"{Camera}/2026-06-14/IMG_0001.JPG.bak", [1]);
        // Some systems put a second file beside each photo on a USB stick.
        _root.Add($"{Camera}/2026-06-14/._IMG_0001.JPG", [1]);
        _root.AddPhoto($"{Camera}/2026-06-14/.thumbs/IMG_0001.JPG");
        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(_root.AddPhoto($"{Camera}/2026-06-14/hidden.JPG"), FileAttributes.Hidden);
            string folder = Path.GetDirectoryName(_root.AddPhoto($"{Camera}/2026-06-14/hidden/IMG_0001.JPG"))!;
            File.SetAttributes(folder, FileAttributes.Hidden | FileAttributes.Directory);
        }

        Assert.Equal(["2026-06-14/IMG_0001.JPG"], await PathsAsync());
    }

    [Fact]
    public async Task Photos_that_are_in_no_visit_folder_are_counted_but_not_shown()
    {
        _root.AddPhoto($"{Camera}/2026-06-14/IMG_0001.JPG");
        _root.AddPhoto($"{Camera}/IMG_0002.JPG");
        _root.Add($"{Camera}/notes.txt", [1]);

        CameraFolder folder = await OpenAsync();

        Assert.Single(folder.Photos);
        Assert.Equal(1, folder.OutsideVisitFolders);
    }

    [Fact]
    public async Task A_file_that_is_damaged_stays_in_the_list_without_a_time()
    {
        byte[] photo = await File.ReadAllBytesAsync(
            _root.AddPhoto($"{Camera}/2026-06-14/a.jpg", "2026:06:14 08:00:00"), TestContext.Current.CancellationToken);
        _root.Add($"{Camera}/2026-06-14/b.jpg", []);
        _root.Add($"{Camera}/2026-06-14/c.jpg", "This is not a photo."u8.ToArray());
        _root.Add($"{Camera}/2026-06-14/d.jpg", photo[..60]);
        // The first segment says that it is longer than the file.
        _root.Add($"{Camera}/2026-06-14/e.jpg", [0xFF, 0xD8, 0xFF, 0xE1, 0xFF, 0xFF, .. "Exif\0\0"u8]);
        // The first segment says that it is shorter than its own length field.
        _root.Add($"{Camera}/2026-06-14/f.jpg", [0xFF, 0xD8, 0xFF, 0xE1, 0x00, 0x00]);
        // The mark of the segment with the time is wrong.
        byte[] wrongMark = SamplePhoto.Make("g", "2026:06:14 08:00:00");
        wrongMark[2] = 0;
        _root.Add($"{Camera}/2026-06-14/g.jpg", wrongMark);

        CameraFolder folder = await OpenAsync();

        Assert.Equal(
            ["a.jpg", "b.jpg", "c.jpg", "d.jpg", "e.jpg", "f.jpg", "g.jpg"],
            folder.Photos.Select(item => item.Path));
        Assert.All(folder.Photos.Skip(1), item => Assert.Null(item.CameraTime));
    }

    [Fact]
    public async Task Other_data_before_the_time_is_not_a_problem()
    {
        byte[] photo = SamplePhoto.Make("a", "2026:06:14 08:00:00");
        byte[] jfif = [0xFF, 0xE0, 0x00, 0x07, .. "JFIF\0"u8];
        byte[] xmp = [0xFF, 0xE1, 0x00, 0x1F, .. "http://ns.adobe.com/xap/1.0/\0"u8];
        _root.Add($"{Camera}/2026-06-14/a.jpg", [.. photo[..2], .. jfif, .. xmp, .. photo[2..]]);

        CameraFolder folder = await OpenAsync();

        Assert.Equal(new DateTime(2026, 6, 14, 8, 0, 0), folder.Photos[0].CameraTime);
    }

    [Fact]
    public async Task The_time_of_a_real_photo_of_a_nest_camera_is_correct()
    {
        byte[] photo = await File.ReadAllBytesAsync(
            Path.Combine(AppContext.BaseDirectory, "Photos", "reconyx-hf2-pro-covert.jpg"),
            TestContext.Current.CancellationToken);
        _root.Add($"{Camera}/2026-06-14/a.jpg", photo);

        CameraFolder folder = await OpenAsync();

        // The strip at the top of the photo shows this time.
        Assert.Equal(new DateTime(2019, 4, 4, 10, 4, 12), folder.Photos[0].CameraTime);
    }

    [Fact]
    public async Task The_app_reads_a_photo_with_a_path_that_is_longer_than_260_characters()
    {
        string deep = string.Join('/', Enumerable.Repeat("a folder with a very long name for this test", 7));
        string file = _root.AddPhoto($"{Camera}/2026-06-14/{deep}/IMG_0001.JPG", "2026:06:14 08:00:00");
        Assert.True(file.Length > 260);

        CameraFolder folder = await OpenAsync();

        Assert.NotNull(folder.Photos[0].CameraTime);
        Assert.Equal(
            await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken),
            await _service.ReadPhotoAsync(folder.Photos[0], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_progress_ends_at_the_number_of_photos()
    {
        for (int number = 0; number < 5; number++)
        {
            _root.AddPhoto($"{Camera}/2026-06-14/{number}.jpg");
        }

        LastValue progress = new();
        await _service.OpenCameraFolderAsync(_root.Folder, Camera, progress, TestContext.Current.CancellationToken);

        Assert.Equal(5, progress.Value);
    }

    [Fact]
    public async Task A_photo_that_the_app_cannot_read_does_not_hide_the_other_photos()
    {
        _root.AddPhoto($"{Camera}/2026-06-14/a.jpg", "2026:06:14 08:00:00");
        string locked = _root.AddPhoto($"{Camera}/2026-06-14/b.jpg", "2026:06:14 07:00:00");
        await using FileStream other = new(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        CameraFolder folder = await OpenAsync();

        Assert.Equal(["a.jpg", "b.jpg"], folder.Photos.Select(photo => photo.Path));
        Assert.Equal(1, folder.UnreadablePhotos);
    }

    [Fact]
    public async Task A_disk_that_goes_away_while_the_app_reads_is_an_error()
    {
        foreach (int number in Enumerable.Range(0, 40))
        {
            _root.AddPhoto($"{Camera}/2026-06-14/{number}.jpg");
        }

        GoneAtFirstReport disk = new(Path.Combine(_root.Folder, Camera));

        await Assert.ThrowsAnyAsync<IOException>(() => _service.OpenCameraFolderAsync(
            _root.Folder, Camera, disk, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_photo_that_another_program_has_open_is_not_a_problem()
    {
        string open = _root.AddPhoto($"{Camera}/2026-06-14/a.jpg", "2026:06:14 08:00:00");
        await using FileStream other = new(open, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        CameraFolder folder = await OpenAsync();

        Assert.NotNull(folder.Photos[0].CameraTime);
        Assert.Equal(0, folder.UnreadablePhotos);
    }

    [Fact]
    public async Task A_folder_that_the_user_may_not_open_is_an_error()
    {
        _root.AddPhoto($"{Camera}/2026-06-14/closed/a.jpg");
        _root.SetClosed($"{Camera}/2026-06-14/closed", true);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(OpenAsync);
    }

    [Fact]
    public async Task A_file_with_an_impossible_size_is_an_error_that_the_user_can_see()
    {
        string file = _root.AddPhoto($"{Camera}/2026-06-14/a.jpg");
        await using (FileStream stream = new(file, FileMode.Open))
        {
            stream.SetLength(PhotoLibrary.MaximumBytes + 1);
        }

        CameraFolder folder = await OpenAsync();

        await Assert.ThrowsAsync<IOException>(
            () => _service.ReadPhotoAsync(folder.Photos[0], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_folder_that_is_gone_is_an_error_and_not_an_empty_folder() =>
        await Assert.ThrowsAnyAsync<IOException>(OpenAsync);

    private sealed class GoneAtFirstReport(string folder) : IProgress<int>
    {
        public void Report(int value)
        {
            if (value == 1)
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    private Task<CameraFolder> OpenAsync() =>
        _service.OpenCameraFolderAsync(_root.Folder, Camera, cancel: TestContext.Current.CancellationToken);

    private async Task<IEnumerable<string>> PathsAsync() =>
        (await OpenAsync()).Photos.Select(photo => $"{photo.VisitFolder}/{photo.Path}");

    private sealed class LastValue : IProgress<int>
    {
        public int Value { get; private set; }

        public void Report(int value) => Value = value;
    }
}
