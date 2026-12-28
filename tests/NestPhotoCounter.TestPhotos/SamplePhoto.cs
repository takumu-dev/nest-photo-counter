using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using SkiaSharp;

namespace NestPhotoCounter.TestPhotos;

/// <summary>Draws photos of a nest that does not exist, with the EXIF data of a camera.</summary>
internal static class SamplePhoto
{
    /// <summary>Makes a JPEG photo.</summary>
    /// <param name="label">The text in the strip below the picture.</param>
    /// <param name="exifTime">The text of the EXIF field, or null for a photo without EXIF data.</param>
    /// <param name="width">The width in pixels. The height is three quarters of it.</param>
    /// <param name="birds">The number of birds.</param>
    public static byte[] Make(string label, string? exifTime, int width = 64, int birds = 2)
    {
        byte[] jpeg = Draw(label, width, width * 3 / 4, birds);
        if (exifTime is null)
        {
            return jpeg;
        }

        // The EXIF data comes directly after the two bytes that start a JPEG file.
        return [.. jpeg.AsSpan(0, 2), .. ExifSegment(exifTime), .. jpeg.AsSpan(2)];
    }

    /// <summary>Writes a time in the form of the EXIF standard.</summary>
    public static string ExifTime(DateTime time) =>
        time.ToString("yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static byte[] ExifSegment(string time)
    {
        const int exifFolder = 26;
        const int text = exifFolder + 18;
        byte[] value = Encoding.ASCII.GetBytes(time + "\0");
        byte[] tiff = new byte[text + value.Length];
        "II*\0"u8.CopyTo(tiff);
        BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(4), 8);
        // The first folder has only the link to the EXIF folder.
        WriteFolder(tiff.AsSpan(8), tag: 0x8769, type: 4, count: 1, exifFolder);
        // The EXIF folder has only the field DateTimeOriginal.
        WriteFolder(tiff.AsSpan(exifFolder), tag: 0x9003, type: 2, (uint)value.Length, text);
        value.CopyTo(tiff, text);

        byte[] segment = [0xFF, 0xE1, 0, 0, .. "Exif\0\0"u8, .. tiff];
        BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), (ushort)(segment.Length - 2));
        return segment;
    }

    private static void WriteFolder(Span<byte> target, ushort tag, ushort type, uint count, uint value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(target, 1);
        BinaryPrimitives.WriteUInt16LittleEndian(target[2..], tag);
        BinaryPrimitives.WriteUInt16LittleEndian(target[4..], type);
        BinaryPrimitives.WriteUInt32LittleEndian(target[6..], count);
        BinaryPrimitives.WriteUInt32LittleEndian(target[10..], value);
    }

    private static byte[] Draw(string label, int width, int height, int birds)
    {
        using SKBitmap bitmap = new(width, height);
        using SKCanvas canvas = new(bitmap);
        using SKPaint paint = new() { IsAntialias = true };
        canvas.Scale(width / 2048f);
        canvas.Clear(new SKColor(0x9F, 0xB8, 0xC6));
        paint.Color = new SKColor(0x4E, 0x74, 0x86);
        canvas.DrawRect(0, 620, 2048, 300, paint);
        paint.Color = new SKColor(0x6B, 0x66, 0x5C);
        canvas.DrawRect(0, 900, 2048, 636, paint);
        paint.Color = new SKColor(0x7D, 0x77, 0x6A);
        canvas.DrawOval(1024, 1000, 1100, 170, paint);

        for (int bird = 0; bird < birds; bird++)
        {
            DrawBird(canvas, paint, 330 + (bird * 380), 1010 + (bird % 2 * 120));
        }

        paint.Color = SKColors.Black;
        canvas.DrawRect(0, 1440, 2048, 96, paint);
        paint.Color = SKColors.White;
        using SKFont font = new(SKTypeface.Default, 56);
        canvas.DrawText(label, 40, 1508, font, paint);
        canvas.Flush();

        using SKData data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    private static void DrawBird(SKCanvas canvas, SKPaint paint, float x, float y)
    {
        paint.Color = new SKColor(0x8A, 0x7A, 0x55);
        canvas.DrawOval(x, y + 150, 170, 45, paint);
        paint.Color = new SKColor(0x1F, 0x23, 0x26);
        canvas.DrawOval(x, y + 40, 85, 120, paint);
        canvas.DrawCircle(x + 20, y - 110, 48, paint);
        paint.Color = SKColors.White;
        canvas.DrawOval(x + 25, y + 55, 50, 95, paint);
        canvas.DrawCircle(x + 32, y - 120, 9, paint);
        paint.Color = new SKColor(0xD9, 0x8A, 0x2B);
        canvas.DrawRect(x + 62, y - 116, 62, 14, paint);
    }
}
