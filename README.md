# Nest photo counter

A desktop app to count birds in the photos of nest cameras. It runs on Windows 11 and
Ubuntu 24.04, needs no network, and never changes a photo.

There is no release yet. The app can show the photos of a camera in the order of their time. The
counting comes next. The [specification](docs/specs/photo-counter-v1.md) describes the full app.

## Use the app

1. Copy the package to a folder of your computer and extract it. An installation, administrator
   rights or a network is not necessary.
   - **Windows:** Double-click `nest-photo-counter.exe`. If Windows says "Windows protected your
     PC", select "More info" and then "Run anyway". The app has no signature, and this is the cause.
   - **Ubuntu:** Double-click `nest-photo-counter`. Do not extract the package on a USB stick. A
     stick with the format FAT32 cannot mark a file as a program, and Ubuntu then says "There is no
     app installed for “Executable” files".
2. Select the folder that contains the camera folders.
3. Select a camera folder. The app shows the photos of all visit folders, sorted by the time of the
   camera. A photo without a time comes last.
4. Go to the next photo with the right arrow or the space bar, and back with the left arrow.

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
