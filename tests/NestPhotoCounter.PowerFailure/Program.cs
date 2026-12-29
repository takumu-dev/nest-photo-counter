using System.Globalization;
using Avalonia;
using Avalonia.Headless;
using NestPhotoCounter.App;
using NestPhotoCounter.PowerFailure;
using NestPhotoCounter.TestPhotos;

// This program is the part of the power failure test that runs in the virtual computer. The program
// tools/power_failure.py starts it, answers it, and stops the virtual computer hard.
switch (args)
{
    case ["photos", string folder]:
        MakePhotos(folder);
        return 0;
    case ["count", string photoRoot, string dataFolder, string seed, .. string[] options]:
        using (HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(GuestApp)))
        {
            int start = int.Parse(seed, CultureInfo.InvariantCulture);
            // Without a result, the session does not wait for the end of the task.
            return await session.Dispatch(
                async () =>
                {
                    try
                    {
                        await new FastCounter(photoRoot, dataFolder, start, options.Contains("unsafe")).RunAsync();
                    }
#pragma warning disable CA1031 // Each error must go to the other computer.
                    catch (Exception error)
#pragma warning restore CA1031
                    {
                        // The end of the session can wait for the window. The other computer must see the error.
                        await Console.Out.WriteLineAsync($"ERROR {error}");
                        Environment.Exit(1);
                    }

                    return 0;
                },
                CancellationToken.None);
        }

    default:
        await Console.Error.WriteLineAsync("photos FOLDER, or count PHOTOS DATA SEED [unsafe]");
        return 1;
}

static void MakePhotos(string folder)
{
    foreach (string camera in new[] { "CAM01_SiteA", "CAM02_SiteB" })
    {
        for (int number = 0; number < 60; number++)
        {
            DateTime time = new DateTime(2026, 6, 14, 6, 0, 0).AddDays(number / 20 * 7).AddMinutes(number * 5);
            string visit = time.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Directory.CreateDirectory(Path.Combine(folder, camera, visit));
            // Small photos, so that the time goes to the counts and not to the pictures.
            File.WriteAllBytes(
                Path.Combine(folder, camera, visit, $"IMG_{(number % 20) + 1:0000}.JPG"),
                SamplePhoto.Make($"{camera} {number}", SamplePhoto.ExifTime(time), 320));
        }
    }
}

namespace NestPhotoCounter.PowerFailure
{
    /// <summary>The real app without a screen.</summary>
    internal static class GuestApp
    {
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder
                .Configure<PhotoCounterApp>()
                .UseSkia()
                .UseHarfBuzz()
                .WithInterFont()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
