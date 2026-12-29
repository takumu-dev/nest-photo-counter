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
    public const string State = "State";
    public const string NotCounted = "Not counted";
    public const string LineIsEmpty = "Not counted: a species has no number";
    public const string Counted = "Counted";
    public const string NoBirds = "No birds";
    public const string NotClear = "Not clear";
    public const string CopySpecies = "Copy species";
    public const string Undo = "Undo";
    public const string DeleteKey = "Del";
    public const string UndoKey = "Ctrl+Z";
    public const string EscapeKey = "Esc";
    public const string EnterKey = "Enter";
    public const string NextNotFinished = "Next not finished";
    public const string Larger = "Larger photo";
    public const string Note = "Note";
    public const string NotePlaceholder = "Note (M)";
    public const string RemoveLines = "Remove the lines";
    public const string KeepLines = "Keep the lines";
    public const string NoteIsFull = "The note is full. It can have 500 characters.";
    public const string CopyNeedsNoLines = "This photo already has species. The app copied nothing.";
    public const string NothingToCopy = "The photo before this one has no species to copy.";
    public const string NothingToUndo = "There is no change to undo since the start of the app.";
    public const string OthersAreFinished = "All other photos of this camera folder are finished.";
    public const string AllAreFinished = "All photos of this camera folder are finished.";
    public const string VisitIsFinished = "All photos of this visit folder are finished.";
    public const string MyWork = "My work";
    public const string MyWorkKey = "F2";
    public const string MyWorkHelp = "Click a camera or a visit, or use the arrow keys and Enter.";
    public const string AllCameras = "All cameras";
    public const string FinishedMark = "✓";
    public const string FolderIsEmpty = "No photos";
    public const string FolderIsNotReadable = "The app cannot open this folder";
    public const string FindingPhotos = "Finding the photos…";
    public const string AreYou = "Are you this observer?";
    public const string NameIsSaved = "The app saves this name with each count.";
    public const string LastPhoto = "Last photo";
    public const string PhotoFolder = "Photo folder";
    public const string Continue = "Yes, continue at the last photo";
    public const string VisitIsGone = "This visit folder is not in the camera folder now.";
    public const string LastPhotoIsGone = "The last photo is not in this camera folder now.";

    public const string UndoPhotoIsGone =
        "The last change belongs to a photo that is not in this camera folder now. The app cannot undo it.";

    public const string NoLines = "Press the key of a species to start.";
    public const string Saving = "Saving…";
    public const string Saved = "Saved";

    public const string Keys =
        "Shift with A, C or E: one less. Tab: type a number\n"
        + "Enter: back to the keys. Shift and Enter: new line in the note";

    public const string Start = "Select the folder that contains the camera folders.";
    public const string NoCameraFolders = "This folder contains no camera folders. Select the folder above them.";
    public const string NoPhotos = "The visit folders of this camera folder contain no JPEG photos.";
    public const string OpeningDatabase = "Opening the saved counts…";

    public const string InUse =
        "The app is already open on this computer. Continue in the other window, and close this one.";

    public const string NewerDatabase =
        "A newer version of the app made the counts on this computer. Use that version. This version does not "
        + "change the counts.";

    public const string MarkNotClear = "You can mark it as \"Not clear\" and write a note.";

    public const string Damaged = "The app cannot show this photo. The file is damaged or is not a JPEG photo. "
        + MarkNotClear;

    public const string Incomplete = "This photo is not complete. A part of the picture is missing.";

    public static string Reading(int count) => $"Reading the photos: {count}";

    public static string Position(int number, int count) => $"{number} of {count}";

    public static string Finished(int count, int all) => $"{count} of {all} finished";

    public static string DiskIsGone(string folder) =>
        "The disk with the photos is not connected. The app keeps all saved counts. Connect the disk again, and the "
        + $"app continues.\n\nPhoto folder: {folder}";

    public static string LastPhotoIsNotSaved(string reason) =>
        $"The app cannot save which photo is open. After a restart, it opens at an earlier photo.\n{reason}";

    public static string NoCopy(string reason) =>
        "No safety copy: the app cannot make a copy of the saved counts at this start. Tell the data manager. You can "
        + $"count, and the app saves each count.\nReason: {reason}";

    public static string OutsideVisitFolders(int count) =>
        $"Photos that are in no visit folder: {count}. The app does not show them.";

    public static string UnreadablePhotos(int count) =>
        $"Photos that the app cannot read: {count}. They are at the end, because their time is not known.";

    public static string CannotRead(string reason) =>
        $"The app cannot read this. Make sure that the disk is connected, and try again.\n\n{reason}";

    public static string CannotReadPhoto(string reason) =>
        $"The app cannot read this photo, but its file is on the disk. {MarkNotClear}\n\n{reason}";

    public static string NotFinished(string photo, IEnumerable<string> species) =>
        $"The photo {photo} is not finished. No number for: {string.Join(", ", species)}";

    public static string RemoveLinesQuestion(string state) =>
        $"This photo has species lines. \"{state}\" removes all of them.";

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
