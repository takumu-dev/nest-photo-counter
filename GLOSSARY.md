# Glossary

Code, tests and documents use these words with these meanings. The
[specification](docs/specs/photo-counter-v1.md#3-glossary) has more words. Each of them comes here
together with its code.

**Photo root**: The folder on a disk that contains the camera folders of one season.

**Camera folder**: A folder directly below the photo root, for example `CAM01_SiteA`. It contains
all photos of one camera. _Avoid_: site, station.

**Visit folder**: A folder directly below a camera folder, for example `2026-06-14`. It contains the
photos of one visit to the camera, also in folders below it.

**Photo**: A JPEG file in a visit folder that is not hidden. Different visit folders can have photos
with the same file name.

**Path of a photo**: The path below the visit folder, with `/` on each system.

**Camera time**: The time that the camera wrote into the photo (EXIF field `DateTimeOriginal`). It
has no time zone, and it can be wrong. _Avoid_: date of the file.

**Photo order**: Camera time first, then the visit folder and the path. Photos without a camera time
are last.

**Species line**: One species in one photo, with three boxes: adults, chicks and eggs. A photo has
one line or none for each species.

**Empty box**: The user did not count. It is not the same as 0, which means that the user looked and
saw none. The code and the database use `null`.

**Species key**: The key that selects a species: a digit from 1 to 9, or a letter that the app does
not use itself.

**State**: "Not counted", "Counted", "No birds" or "Not clear". The species lines decide between the
first two. The user selects the other two, and such a photo has no species lines.

**Finished photo**: A photo with each state except "Not counted". One species line with three empty
boxes is sufficient to make a photo not finished.

**Change**: One action of the user that the app saves and can undo. A number or a note that the user
types is one change, although the app saves each character.

**Observer**: A person who counts. _Avoid_: user, when the text is about the author of a count.

**Progress**: The number of finished photos and of all photos in a visit folder or a camera folder.
Only photos that are on the disk now are in these numbers. The screen "My work" shows them.

**Last photo**: The photo that was open when the app stopped. The app saves it before it shows the
photo, and continues there after a start.

**Count type**: First count or check count. A check count is a second count by another person.

**Migration**: One numbered step that changes the tables of the database. The database saves the
number of its last step.

**Copy of the database**: A file that the app makes at each start. It keeps the copies of the last
10 starts, and the first copy of each of the last 10 days with a start. _Avoid_: backup, which is a
file that the user saves.

**Fingerprint**: The SHA-256 value of all bytes of a photo file.

**Extra files**: Files that only one receiver gets in a package. They are never in the repository
and never in a public release.
