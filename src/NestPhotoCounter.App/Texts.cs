namespace NestPhotoCounter.App;

/// <summary>All texts of the screens, so that a person can check them in one place.</summary>
internal static class Texts
{
    public const string AppName = "Nest photo counter";
    public const string SelectPhotoRoot = "Select photo folder…";
    public const string SelectPhotoRootTitle = "Select the folder that contains the camera folders";
    public const string SelectCameraFolder = "Select a camera folder";
    public const string CameraFolder = "Camera folder";
    public const string VisitFolder = "Visit folder";
    public const string FileName = "File name";
    public const string CameraTime = "Camera time";
    public const string Photo = "Photo";
    public const string NoCameraTime = "No time in the photo";
    public const string Previous = "Previous";
    public const string Next = "Next";
    public const string Keys = "Right arrow or space: next photo\nLeft arrow: previous photo";
    public const string Start = "Select the folder that contains the camera folders.";
    public const string NoCameraFolders = "This folder contains no camera folders. Select the folder above them.";
    public const string SelectCamera = "Select a camera folder at the top.";
    public const string NoPhotos = "The visit folders of this camera folder contain no JPEG photos.";
    public const string Damaged = "The app cannot show this photo. The file is damaged or is not a JPEG photo.";

    public const string Incomplete = "This photo is not complete. A part of the picture is missing.";

    public static string Reading(int count) => $"Reading the photos: {count}";

    public static string Position(int number, int count) => $"{number} of {count}";

    public static string OutsideVisitFolders(int count) =>
        $"Photos that are in no visit folder: {count}. The app does not show them.";

    public static string UnreadablePhotos(int count) =>
        $"Photos that the app cannot read: {count}. They are at the end, because their time is not known.";

    public static string CannotRead(string reason) =>
        $"The app cannot read this. Make sure that the disk is connected, and try again.\n\n{reason}";
}
