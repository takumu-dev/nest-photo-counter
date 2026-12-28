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

**Fingerprint**: The SHA-256 value of all bytes of a photo file.

**Extra files**: Files that only one receiver gets in a package. They are never in the repository
and never in a public release.
