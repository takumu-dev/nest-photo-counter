# Nest photo counter

A desktop app to count birds in the photos of nest cameras. It runs on Windows 11 and
Ubuntu 24.04, needs no network, and never changes a photo.

The project is at its start, and there is no release yet.

## Work on the code

You need git and Python 3.12 or newer. Turn on the checks before a push one time in each clone:

```sh
git config core.hooksPath .githooks
git config privatewords.file /path/to/your/private-words.txt
```

The history of this repository is public. Thus the check reads each new commit and stops the push
if it finds a word from your private word list, or if there is no list. The list has one word on
each line. Keep it outside the clone.

## Copyright

Copyright (c) 2026 takumu-dev. All rights reserved.

This code is public so that people can read it. That does not give a right to use, copy, change or
share the code or the app. For such a right, you need a written permission.
