# Nest photo counter

A desktop app to count birds in the photos of nest cameras. It runs on Windows 11 and
Ubuntu 24.04, needs no network, and never changes a photo.

There is no release yet. The app can show the photos of a camera in the order of their time, and
count the birds of a photo with the keyboard. It can also mark a photo as "No birds" or "Not clear",
save a note, and undo the last changes. It shows how many photos are finished, and continues at the
last photo after a restart. The species and the observer are samples. The
[specification](docs/specs/photo-counter-v1.md) describes the full app.

## Use the app

1. Copy the package to a folder of your computer and extract it. An installation, administrator
   rights or a network is not necessary.
   - **Windows:** Double-click `nest-photo-counter.exe`. If Windows says "Windows protected your
     PC", select "More info" and then "Run anyway". The app has no signature, and this is the cause.
   - **Ubuntu:** Double-click `nest-photo-counter`. Do not extract the package on a USB stick. A
     stick with the format FAT32 cannot mark a file as a program, and Ubuntu then says "There is no
     app installed for “Executable” files".
2. Select the folder that contains the camera folders.
3. The app shows "My work": the finished photos of each camera folder and each visit folder. Select
   one with a click, or with the arrow keys and `Enter`. It opens at its first photo that is not
   finished. The photos are in the order of the camera time. A photo without a time comes last.
4. Go to the next photo with the right arrow or the space bar, and back with the left arrow. `F2`
   shows "My work" again.

When you start the app again, it shows your name and the last photo. Press `Enter` if the name is
correct, and the app continues at this photo. This is also the case after a power failure.

You can remove the disk with the photos during the work. The app keeps the counts and says that the
disk is not connected. Connect the disk again, and the app continues. If the disk now has another
letter or place, select the photo folder again.

### Count a photo

| Key                         | Action                                                             |
| --------------------------- | ------------------------------------------------------------------ |
| Key of a species            | Select the species. The app adds its line if there is none         |
| `A`, `C`, `E`               | One adult, chick or egg more in the selected line                  |
| `Shift` with `A`, `C`, `E`  | One less, but never less than 0                                    |
| `Tab`                       | Go to the next box to type a number. `Enter` goes back to the keys |
| `Delete`                    | Remove the selected line                                           |
| `D`                         | Copy the species of the photo before, with empty boxes             |
| `B`                         | "No birds", then go to the next photo                              |
| `U`                         | "Not clear"                                                        |
| `M`                         | Write a note. `Enter` goes back to the keys                        |
| `N`                         | Go to the next photo that is not finished                          |
| `Z`                         | Make the photo larger, or go back. The mouse moves the photo       |
| `Ctrl` with `Z`             | Undo the last change, also in an earlier photo                     |

An empty box means "not counted", and 0 means "looked, and saw none".

A photo is finished when each of its species has a number, or when it is "No birds" or "Not clear".
These two states have no species. The app asks before it removes them. A photo that is damaged can be
"Not clear" and can have a note.

The app can undo the last 100 changes since its start. All actions are also possible with the mouse.
A click in a box selects the old number, so that the new number replaces it.

The app saves each change immediately. When it shows "Saved", the change is on the disk, also if the
power fails after that. The counts are in the user data folder of the computer, and not in the folder
of the app. A new version of the app thus finds them again:

- **Windows:** `%LOCALAPPDATA%\nest-photo-counter`
- **Ubuntu:** `~/.local/share/nest-photo-counter`

At each start, the app also makes a copy of the counts in the folder `copies` in that place. It
keeps the copies of the last 10 starts, and the first copy of each of the last 10 days with a start.
The first copy of a day has all counts of the days before. To go back to a copy:

1. Close the app.
2. Move `sample-season.sqlite` to a different folder. If there is a file with the same name and
   `-wal` at its end, move it too.
3. Copy the file from `copies` to the place of the old file, and give it the name
   `sample-season.sqlite`.

### Folders

The app needs this structure of the folders. The names can be different:

```text
photos/                 the folder that you select
  CAM01_SiteA/          one folder for each camera
    2026-06-14/         one folder for each visit to the camera
      IMG_0001.JPG
    2026-06-21/
      IMG_0001.JPG
```

## Work on the code

You need the .NET SDK of [global.json](global.json) and Python 3.12 or newer. This command runs all
checks and makes the packages for both systems in the folder `out`:

```sh
python tools/check.py
```

Before your first push, turn on the checks of the push. [CONTRIBUTING.md](CONTRIBUTING.md) says how.

## Copyright

Copyright (c) 2026 takumu-dev. All rights reserved.

This code is public so that people can read it. That does not give a right to use, copy, change or
share the code or the app. For such a right, you need a written permission.
