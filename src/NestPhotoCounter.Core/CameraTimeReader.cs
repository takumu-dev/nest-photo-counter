using System.Buffers.Binary;
using System.Globalization;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Jpeg;

namespace NestPhotoCounter.Core;

/// <summary>Reads the EXIF value DateTimeOriginal from a JPEG file.</summary>
internal static class CameraTimeReader
{
    private const byte ExifData = 0xE1;

    /// <summary>
    /// Gives the camera time, or null if the content has no correct time. An error of the disk is an
    /// exception. If it were not, photos would get a wrong place in the order without a message.
    /// </summary>
    public static DateTime? Read(Stream photo) => FindExif(photo) is { } exif ? Parse(exif) : null;

    // The library can also read the full file, but it then has the same exception for an error of the
    // disk and for a damaged photo.
    private static byte[]? FindExif(Stream photo)
    {
        // The two bytes that start each JPEG file.
        photo.Seek(2, SeekOrigin.Begin);
        Span<byte> head = stackalloc byte[4];
        while (photo.ReadAtLeast(head, 4, throwOnEndOfStream: false) == 4 && head[0] == 0xFF)
        {
            // The length in the file includes its own two bytes. A damaged file can have a lower value.
            int length = Math.Max(BinaryPrimitives.ReadUInt16BigEndian(head[2..]) - 2, 0);
            if (head[1] != ExifData)
            {
                photo.Seek(length, SeekOrigin.Current);
                continue;
            }

            byte[] content = new byte[length];
            photo.ReadAtLeast(content, length, throwOnEndOfStream: false);
            // XMP data uses the same mark.
            if (content.AsSpan().StartsWith("Exif\0\0"u8))
            {
                return content;
            }
        }

        return null;
    }

    private static DateTime? Parse(byte[] exif)
    {
        JpegSegment segment = new(JpegSegmentType.App1, exif, offset: 0);
        string? text = new ExifReader()
            .ReadJpegSegments([segment])
            .OfType<ExifSubIfdDirectory>()
            .Select(folder => folder.GetString(ExifDirectoryBase.TagDateTimeOriginal))
            .FirstOrDefault(value => value is not null);
        return DateTime.TryParseExact(
            text?.Trim(' ', '\0'),
            "yyyy:MM:dd HH:mm:ss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out DateTime time)
            ? time
            : null;
    }
}
