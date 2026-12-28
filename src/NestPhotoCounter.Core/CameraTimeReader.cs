using System.Buffers.Binary;
using System.Globalization;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Jpeg;

namespace NestPhotoCounter.Core;

/// <summary>Reads the EXIF value DateTimeOriginal from a JPEG file.</summary>
internal static class CameraTimeReader
{
    private const byte StartOfPicture = 0xDA;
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
        Span<byte> head = stackalloc byte[4];
        if (photo.ReadAtLeast(head[..2], 2, throwOnEndOfStream: false) < 2 || head is not [0xFF, 0xD8, ..])
        {
            return null;
        }

        while (photo.ReadAtLeast(head, 4, throwOnEndOfStream: false) == 4 && head[0] == 0xFF)
        {
            int length = BinaryPrimitives.ReadUInt16BigEndian(head[2..]) - 2;
            if (length < 0 || head[1] == StartOfPicture)
            {
                return null;
            }

            if (head[1] != ExifData)
            {
                photo.Seek(length, SeekOrigin.Current);
                continue;
            }

            byte[] content = new byte[length];
            if (photo.ReadAtLeast(content, length, throwOnEndOfStream: false) < length)
            {
                return null;
            }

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
