namespace NestPhotoCounter.Core;

/// <summary>What the app finds when it opens the database.</summary>
public enum DatabaseState
{
    /// <summary>The app can read and save counts.</summary>
    Ready,

    /// <summary>Another copy of the app uses the database.</summary>
    InUse,

    /// <summary>A newer version of the app made the database. This version does not change it.</summary>
    Newer,

    /// <summary>The disk does not support the mode that keeps each saved count after a power failure.</summary>
    NoSafeMode,
}
