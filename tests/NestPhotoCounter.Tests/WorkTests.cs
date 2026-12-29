using NestPhotoCounter.Core;
using Xunit;

namespace NestPhotoCounter.Tests;

/// <summary>The progress of the observer and the last photo, through the app service.</summary>
public sealed class WorkTests : IDisposable
{
    private const string Camera = "CAM01_SiteA";
    private const string OtherCamera = "CAM02_SiteB";
    private readonly PhotoRoot _root = new();
    private readonly List<AppService> _services = [];

    public void Dispose()
    {
        _services.ForEach(service => service.Dispose());
        _root.Dispose();
    }

    [Fact]
    public async Task The_numbers_of_each_camera_and_each_visit_agree_with_the_folders()
    {
        // The first visit has 3 photos, one of them in a folder below it. The second visit has 2.
        _root.AddPhoto($"{Camera}/2026-06-14/IMG_0001.JPG");
        _root.AddPhoto($"{Camera}/2026-06-14/IMG_0002.jpeg");
        _root.AddPhoto($"{Camera}/2026-06-14/101RECNX/IMG_0001.JPG");
        _root.AddPhoto($"{Camera}/2026-06-21/IMG_0001.JPG");
        _root.AddPhoto($"{Camera}/2026-06-21/IMG_0002.JPG");
        _root.AddPhoto($"{OtherCamera}/2026-06-14/IMG_0001.JPG");
        // These files are not photos of a visit.
        _root.AddPhoto($"{Camera}/IMG_0009.JPG");
        _root.AddPhoto($"{Camera}/2026-06-14/._IMG_0001.JPG");
        _root.Add($"{Camera}/2026-06-14/notes.txt", [1]);
        Directory.CreateDirectory(Path.Combine(_root.Folder, Camera, "2026-06-28"));
        Directory.CreateDirectory(Path.Combine(_root.Folder, "CAM03_SiteC"));
        AppService service = await StartAsync();
        PhotoCount finished = PhotoCount.Empty.Mark(PhotoState.NoBirds);
        await SaveAsync(service, Camera, "2026-06-14", "101RECNX/IMG_0001.JPG", finished);
        await SaveAsync(service, Camera, "2026-06-14", "IMG_0002.jpeg", PhotoCount.Empty.Mark(PhotoState.NotClear));
        await SaveAsync(service, Camera, "2026-06-21", "IMG_0001.JPG", PhotoCount.Empty.WithNote("Only a note"));
        await SaveAsync(service, OtherCamera, "2026-06-14", "IMG_0001.JPG", finished);
        // The file of this finished photo is not on the disk now.
        await SaveAsync(service, Camera, "2026-06-21", "IMG_0077.JPG", finished);

        IReadOnlyList<CameraWork> work = await service.FindWorkAsync(
            _root.Folder, TestContext.Current.CancellationToken);

        Assert.Equal([Camera, OtherCamera, "CAM03_SiteC"], work.Select(camera => camera.Name));
        Assert.Equal([new("2026-06-14", 2, 3), new VisitWork("2026-06-21", 0, 2)], work[0].Visits);
        Assert.Equal((2, 5), (work[0].Finished, work[0].Photos));
        Assert.Equal([new VisitWork("2026-06-14", 1, 1)], work[1].Visits);
        Assert.Equal((0, 0), (work[2].Finished, work[2].Photos));
        Assert.All(work, camera => Assert.True(camera.IsReadable));
    }

    [Fact]
    public async Task One_camera_folder_that_the_user_may_not_open_does_not_hide_the_others()
    {
        _root.AddPhoto($"{Camera}/2026-06-14/a.jpg");
        _root.AddPhoto($"{OtherCamera}/2026-06-14/a.jpg");
        _root.SetClosed($"{Camera}/2026-06-14", true);
        AppService service = await StartAsync();

        IReadOnlyList<CameraWork> work = await service.FindWorkAsync(
            _root.Folder, TestContext.Current.CancellationToken);

        Assert.Equal([false, true], work.Select(camera => camera.IsReadable));
        Assert.Equal(1, work[1].Photos);
    }

    [Fact]
    public async Task The_work_of_a_disk_that_is_gone_is_an_error()
    {
        AppService service = await StartAsync();

        await Assert.ThrowsAnyAsync<IOException>(
            () => service.FindWorkAsync(
                Path.Combine(_root.Folder, "gone"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_last_photo_is_there_after_a_restart()
    {
        _root.AddPhoto($"{Camera}/2026-06-14/a.jpg");
        _root.AddPhoto($"{Camera}/2026-06-14/101RECNX/a.jpg");
        AppService service = await StartAsync();
        Assert.Null(await service.ReadLastPhotoAsync());
        CameraFolder folder = await service.OpenCameraFolderAsync(
            _root.Folder, Camera, null, TestContext.Current.CancellationToken);
        await service.SaveLastPhotoAsync(folder.Photos[1]);
        await service.SaveLastPhotoAsync(folder.Photos[0]);
        service.Dispose();

        Photo? last = await (await StartAsync()).ReadLastPhotoAsync();

        Assert.NotNull(last);
        Assert.Equal("101RECNX/a.jpg", last.Path);
        Assert.True(last.IsSameAs(folder.Photos[0]));
        Assert.Equal((_root.Folder, Camera, "2026-06-14"), (last.PhotoRoot, last.CameraFolder, last.VisitFolder));
    }

    private async Task<AppService> StartAsync()
    {
        AppService service = new(_root.DataFolder);
        _services.Add(service);
        Assert.Equal(DatabaseState.Ready, await service.OpenDatabaseAsync());
        return service;
    }

    private Task SaveAsync(AppService service, string camera, string visit, string path, PhotoCount count) =>
        service.SaveCountAsync(new Photo(_root.Folder, camera, visit, path), count);
}
