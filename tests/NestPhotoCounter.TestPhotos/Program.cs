using System.Globalization;
using NestPhotoCounter.TestPhotos;

if (args is not [string target] || Directory.Exists(target))
{
    await Console.Error.WriteLineAsync("Give the path of a new folder for the test photos.");
    return 1;
}

// Each visit uses the same file names, as real cameras do.
string[] cameras = ["CAM01_SiteA", "CAM02_SiteB"];
DateTime[] visits = [new(2026, 6, 14), new(2026, 6, 21), new(2026, 6, 28)];
const int PhotosOfVisit = 8;

foreach (string camera in cameras)
{
    foreach (DateTime visit in visits)
    {
        string date = visit.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string folder = Path.Combine(target, camera, date);
        Directory.CreateDirectory(folder);
        for (int number = 1; number <= PhotosOfVisit; number++)
        {
            DateTime time = visit.AddHours(6 + number);
            string label = string.Create(
                CultureInfo.InvariantCulture, $"{time:yyyy-MM-dd HH:mm:ss}   {camera}   SAMPLE");
            // 3 megapixels, as the photos of many nest cameras.
            byte[] photo = SamplePhoto.Make(
                label, SamplePhoto.ExifTime(time), 2048, birds: ((number * 2) + visit.Day) % 5);
            await File.WriteAllBytesAsync(
                Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"IMG_{number:0000}.JPG")), photo);
        }
    }
}

// Special cases in the last visit of the first camera.
string last = Path.Combine(target, cameras[0], "2026-06-28");
byte[] withoutTime = SamplePhoto.Make("NO CAMERA TIME   SAMPLE", null, 2048);
await File.WriteAllBytesAsync(Path.Combine(last, "IMG_0009.JPG"), withoutTime);
await File.WriteAllBytesAsync(Path.Combine(last, "IMG_0010.JPG"), withoutTime[..(withoutTime.Length / 2)]);
await File.WriteAllTextAsync(Path.Combine(last, "IMG_0011.JPG"), "This is not a photo.");
await File.WriteAllTextAsync(Path.Combine(last, "notes.txt"), "The app ignores this file.");
Console.WriteLine($"The test photos are in {Path.GetFullPath(target)}.");
return 0;
