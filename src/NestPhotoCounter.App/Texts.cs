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
    public const string Observer = "Observer";
    public const string Species = "Species";
    public const string Adults = "Adults";
    public const string Chicks = "Chicks";
    public const string Eggs = "Eggs";
    public const string AddAdult = "+ Adult";
    public const string AddChick = "+ Chick";
    public const string AddEgg = "+ Egg";
    public const string RemoveAdult = "− Adult";
    public const string RemoveChick = "− Chick";
    public const string RemoveEgg = "− Egg";
    public const string RemoveLine = "Remove line";
    public const string EmptyBox = "–";
    public const string NoLines = "Press the key of a species to start.";
    public const string Saving = "Saving…";
    public const string Saved = "Saved";

    public const string Keys =
        "A, C, E: one adult, chick or egg more. With Shift: one less\n"
        + "Tab: type a number. Enter: back to the keys\nDelete: remove the selected line\n"
        + "Space or right arrow: next photo. Left arrow: previous";

    public const string Start = "Select the folder that contains the camera folders.";
    public const string NoCameraFolders = "This folder contains no camera folders. Select the folder above them.";
    public const string SelectCamera = "Select a camera folder at the top.";
    public const string NoPhotos = "The visit folders of this camera folder contain no JPEG photos.";
    public const string OpeningDatabase = "Opening the saved counts…";

    public const string InUse =
        "The app is already open on this computer. Continue in the other window, and close this one.";

    public const string NewerDatabase =
        "A newer version of the app made the counts on this computer. Use that version. This version does not "
        + "change the counts.";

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

    public static string CannotOpenDatabase(string folder, string reason) =>
        $"The app cannot open the saved counts in the folder {folder}. You cannot count now. The app did not change "
        + $"the counts.\n\n{reason}";

    public static string NoSafeMode(string folder) =>
        $"The disk with the folder {folder} cannot save counts in a safe way. You cannot count now. This folder must "
        + "be on the internal disk of the computer.";

    public static string CannotReadCounts(string reason) =>
        $"The app cannot read the saved counts. Close the app and start it again.\n\n{reason}";

    public static string NotSaved(string reason) =>
        "Not saved. Do not close the app. Make sure that the disk of this computer has free space. The app tries "
        + $"again at your next change or when you go to another photo.\n{reason}";

    public static string NotSavedAtClose(string reason) =>
        $"Not saved. If you close the window again, the last change of this photo is lost.\n{reason}";
}
