# Nest photo counter: specification of version 1

Status: draft.

## 1. Problem

An organization studies seabirds with 12 automatic nest cameras. The cameras make about 40,000 photos in one season. People open each photo in a file viewer and type the counts in a spreadsheet. This is slow. The cameras use the same file names again and again in different folders, so people write counts for the wrong photo. The clocks of some cameras are wrong.

The field station has no network. The results of several people come together on USB sticks.

## 2. Solution

A desktop app shows one photo at a time. People count with the keyboard. The app writes the camera, the folder and the file name itself. It saves each change immediately, finds the photos for a second count, combines the results of several people on one main computer, and makes one CSV file for R.

The app runs on Windows 11 and Ubuntu 24.04. It starts from a folder, without administrator rights. It never opens a network connection and never changes a photo.

The app is in English and Norwegian (bokmål).

### Not in version 1

- Bird recognition, video, maps, statistics and a web version.
- Points on the photo. The data model keeps room for them.
- Import of old results.
- A final count from two counts. The scientists do this in R.
- Encryption of the results files.
- Automatic updates.

## 3. Glossary

| Word | Meaning |
| --- | --- |
| Project | All seasons of one organization. A project has one project number. |
| Project number | 16 random bytes. The main computer makes them one time. They never change. |
| Season file | The file with the species, the observers, the cameras, the work plan and the check percentages. It has a version number. |
| Main computer | The one computer that changes the season file and combines the results. |
| Photo root | The folder on a disk that contains the camera folders of one season. |
| Camera folder | A folder directly below the photo root, for example `CAM01_SiteA`. |
| Camera code | The part of the camera folder name before the first `_`, for example `CAM01`. |
| Visit folder | A folder directly below a camera folder, for example `2026-06-14`. It contains the photos of one visit to the camera. |
| Fingerprint | The SHA-256 value of all bytes of a photo file. |
| Observer | A person who counts. |
| First count | The count of all photos of a camera. |
| Check count | The second, blind count of the check photos of a camera. |
| Check photo | A photo that the rule of section 5.4 selects. |
| Species line | One species in one photo with three boxes: adults, chicks, eggs. |
| Finished photo | A photo that has a complete result. See section 5.2. |
| Results file | All counts of one observer on one computer, with the name and the date. |
| Result set | The part of a results file for one camera folder, one visit folder, one observer and one count type (first or check). |
| Computer number | 16 random bytes that the app makes at its first start on a computer. |

## 4. Users

| User | Can do |
| --- | --- |
| Observer | Select their name, count photos, correct the time of a visit folder, save a results file. |
| Data manager | All that an observer can do. On the main computer also: change the season file, combine results, make the CSV file, make and restore a full backup. |

There is no sign-in and no password. The app shows the name of the observer on each screen, because a wrong name is the most probable mistake.

### User stories

1. As an observer, I start the app from a folder without administrator rights, so that I can use it in the field.
2. As an observer, I open a camera folder and see the first photo that is not finished.
3. As an observer, I count adults, chicks and eggs of several species with the keyboard only.
4. As an observer, I mark a photo as "No birds" or "Not clear" with one key.
5. As an observer, I copy the species lines of the photo before, without the counts, so that I do not select the same species again.
6. As an observer, I undo a mistake.
7. As an observer, I continue at the same photo after a power failure.
8. As an observer, I see my progress for each camera and each visit.
9. As an observer, I correct a wrong camera clock for one visit folder, for all visits of a camera, or for one part of a visit folder.
10. As a check counter, I get only the check photos, and I never see the first count.
11. As a check counter without the photos, I get a USB stick with only the check photos.
12. As an observer, I save all my results to a USB stick.
13. As a data manager, I change the species, the observers, the work plan and the check percentage during the season.
14. As a data manager, I see the person, the date and the number of photos of both files before a newer file replaces older results.
15. As a data manager, I undo the last combine.
16. As a data manager, I make one CSV file that R reads without a manual change.
17. As a data manager, I make a second CSV file for other organizations, without place names, notes and observer names.
18. As a data manager, I see which visit folders contain photos with a GPS position.
19. As a data manager, I move the counts of a folder to the correct observer.
20. As a data manager, I save and restore a full backup.
21. As an observer or data manager, I select English or Norwegian.

## 5. Rules

### 5.1 Photos

- On one computer, the app identifies a photo by the camera folder, the visit folder and the file path below the visit folder. File names alone are not unique.
- Between computers, the app identifies a photo by its fingerprint. A renamed folder on one computer thus does not make a second photo.
- The app reads files with the extension `.jpg` or `.jpeg`, in capital or small letters. It ignores hidden files and other files. It also reads folders below a visit folder.
- The order of the photos is the camera time, then the file path. A photo without a time comes last.
- The app opens photo files only for reading.
- The app calculates the fingerprints in the background and saves them. The first count can start before they are complete. The check count of a visit folder can start only when all its fingerprints are complete. The screen shows the progress.
- If the size or the change time of a file is different from the saved values, the app calculates the fingerprint again.

What the app does in special cases:

| Case | Action |
| --- | --- |
| The same fingerprints are in a folder with a new name, and the old folder is gone | The app shows both names and asks if the folder was renamed. After "yes", the counts move to the new name. |
| The same fingerprint is two times in one photo root | The app shows both paths. The user selects the one to count. The other one gets no CSV line. If the other one already has a count, the count moves to the selected one. If both have different counts, the app shows both and the user selects one. |
| The file is damaged and the app cannot show it | The app shows a message in place of the photo. The user can mark it "Not clear", write a note, or go to the next photo. It is finished when it is "Not clear". It cannot have counts or be "No birds". |
| The disk is removed during the work | The app keeps all saved counts, tells the user and continues by itself when the disk is back. The user can still count the photo that is on the screen. If the disk then has another letter or place, the user selects the photo root again, and the app continues at the same photo. |
| The fingerprint of a photo with a count changed | The app keeps the count and lists the photo. The combine report shows it too. |

### 5.2 Counting

A photo has one of these states:

| State | Meaning |
| --- | --- |
| Not counted | The user did nothing, or a species line has three empty boxes. |
| Counted | There is one species line or more, and each line has a number in one box or more. |
| No birds | The user looked and saw no bird, chick or egg. |
| Not clear | The user cannot count, for example because of fog. |

"Counted", "No birds" and "Not clear" are finished.

- **Empty is not zero.** An empty box means "not counted". A 0 means "looked, and saw none".
- A box holds a whole number from 0 to 9999.
- A photo has one line or none for each species. "Unknown bird" is one more species that always exists. Nobody can remove it, but its key can change.
- "No birds" and "Not clear" have no species lines. If the photo has lines, the app asks before it removes them.
- If the user adds a species line to a photo with "No birds" or "Not clear", this state ends.
- A note is possible in each state. It has 500 characters or fewer. A note alone does not finish a photo.
- If the user leaves a photo that has an empty species line, the app says that the photo is not finished. It does not block.

### 5.3 Keys

| Key | Action |
| --- | --- |
| Species key | Select the species. Add its line if there is none. "Unknown bird" also has a species key. |
| `A`, `C`, `E` | Add one adult, chick or egg to the selected line. An empty box becomes 1. |
| `Shift` with `A`, `C`, `E` | Remove one. The number does not go below 0. An empty box stays empty. |
| `Tab` | Go to the next box to type a number. `Enter` goes back to the keys. An empty text makes the box empty. |
| `Delete` | Remove the selected line. |
| `B` | "No birds", then go to the next photo. |
| `U` | "Not clear". |
| `D` | Copy (duplicate) the species lines of the photo before, with empty boxes. Only if this photo has no lines. |
| `M` | Open the note. `Enter` goes back to the keys. `Shift` and `Enter` start a new line. |
| `Space`, right arrow | Next photo. |
| Left arrow | Previous photo. |
| `N` | Next photo that is not finished. After the last photo, the search continues at the first one. |
| `Z` | Make the photo larger, or go back. The mouse, or `Shift` with an arrow key, moves the visible part. The next photo shows complete. |
| `F2` | Show "My work" with the progress. |
| `Ctrl` and `Z` | Undo the last change, also in an earlier photo. The app then shows that photo. |

- The data manager gives each species a key: a digit from 1 to 9, or a letter that is not in the table. "Unknown bird" starts with the key `X`. Two active species cannot have the same key.
- The app uses these letters itself: `A`, `B`, `C`, `D`, `E`, `M`, `N`, `U` and `Z`. When a user selects one of them for a species, the season screen does not accept it. A clear message says what the app uses the key for and which letters are free.
- The key `0` has no function outside a box. If it selected a species, a person who wants to type "0 eggs" could add a line by mistake.
- Caps Lock has no effect. `Shift` with a species key does nothing.
- The digits of the number block work in the same way.
- A key acts only on the photo that is on the screen. When the user presses a key before the new photo is visible, the app ignores it. If it did not, a fast user could give a count to a photo that they did not see.
- `Ctrl` and `Z` works for the last 100 changes since the start of the app. An undo is also a saved change. A number or a note that the user types is one change. While the user types in the note, `Ctrl` and `Z` changes only the text of the note.
- `B`, and `Ctrl` and `Z`, act one time for each press. If the user holds the key down, the app does not mark or undo more.
- All actions are also possible with the mouse. A click in a box selects the old number, the same as `Tab`, so that the new number replaces it.

### 5.4 Check photos

Each computer finds the check photos itself. It needs only the season file and the photo.

**Rule.** Let P be the project number (16 bytes) and F the fingerprint (32 bytes). Calculate SHA-256 of P followed by F. Read the first 8 bytes as a whole number X without a sign, with the most significant byte first. Let H be the check percentage in hundredths of one percent, from 0 to 10,000. The photo is a check photo if and only if:

```
X * 10000 < H * 2^64
```

Use whole numbers of 128 bits. Do not use decimal numbers, because two computers could round in different ways.

These examples are a part of the rule. P is `000102030405060708090a0b0c0d0e0f` and F is the SHA-256 value of the text.

| Text | X (hexadecimal) | Percent | Check photo at 5% (H = 500) | At 8% (H = 800) |
| --- | --- | --- | --- | --- |
| `photo-1` | `22daa53643c93268` | 13.61 | no | no |
| `photo-4` | `120080b952c8c7c5` | 7.03 | no | yes |
| `photo-39` | `0588b6f8dcbd9bb8` | 2.16 | yes | yes |
| `photo-48` | `16985f6afbca6b4f` | 8.83 | no | no |
| `photo-74` | `0b922b0204d41d9e` | 4.52 | yes | yes |

Results of the rule:

- The selection does not depend on the file name, the folder name, the order or the other photos.
- A higher percentage keeps all earlier check photos and adds new ones.
- The share is random. For a camera with 3,333 photos and 5%, it is between 4.2% and 5.7% in 95% of the cases. The app always shows the real number.

**Percentage with a start date.** The season file has one percentage or more, each with a start date. A visit folder uses the newest percentage whose start date is not later than the date of the visit folder.

- The date of a visit folder is the first 10 characters of its name, if they are a correct date in the form `YYYY-MM-DD`. The app does not use the camera time, because the clock can be wrong.
- A visit folder without such a date, or with a date before the first start date, uses the first percentage. The app shows a notice.
- The app saves the date when it sees the folder for the first time. A later new name does not change the saved date.
- One limit remains: if a folder has a different date in its name on two computers, and the season has more than one percentage, the two selections can be different. The combine report then shows these photos.

**Work plan.** For each camera, the season file names one first counter and one check counter. They must be different people. Both can be empty. An observer can also select a camera that the plan does not give to them, as a first count or as a check count. The combine report shows this.

**Copy of the check photos.** An observer who has a camera folder can copy only its check photos to another disk. The copy has the same folder and file names. The app compares the fingerprint of each copied file. The copy also contains the number of photos of each full visit folder.

The names on this copy show which photos are check photos. Thus the app refuses the copy while the selected observer is the first counter of that camera and their first count of the visit folder is not finished. The copy screen never shows the file names.

### 5.5 Blind counts

- The check counter sees "Check count" and the camera code. The app does not say if a first count exists.
- The app does not tell the first counter which photos are check photos. It shows only the number for the folder. The copy of the check photos has its own rule in section 5.4.
- The counting screen shows only the counts of the selected observer with the selected count type.
- Only the results screen of the main computer shows the counts of all people.
- One person cannot do the first count and the check count of the same visit folder on one computer. The combine report shows it if it happens on two computers.
- The blind count depends on each person selecting their own name. This is not a protection against a person who wants to see the other count.

### 5.6 Time correction

- The camera time is the EXIF value `DateTimeOriginal`. The app reads it as a time without a time zone. The app never converts it and never changes to or from summer time.
- The user selects a photo with a known time and types the correct date and time. The app calculates the difference in seconds and shows an example.
- The difference is valid for one visit folder, or for all visit folders of this camera that exist on this computer. A later visit folder starts with no correction.
- The user can also correct only a part of a visit folder: from one photo to the end, or from the start to one photo. The order is the camera time. The photos of the other part keep their difference, or no correction. The photo with the known time can be any photo of the part.
- A visit folder has one such limit or none. Thus it has two parts at most, and each part has its own difference. A limit is not possible for all visit folders at the same time. The user can remove it.
- **The clock went forward**, for example to summer time: the user corrects from the first photo with the wrong time to the end.
- **The clock started again some years before**, for example in 2020 after a battery change: these photos come first in the visit folder. The user corrects from the start to the last photo with the old year. If the camera times of a visit folder have a gap of more than 30 days, the app proposes the limit at the largest gap.
- **The clock went back by a short time**, for example one hour: photos from before and after the change can have the same camera times. The app cannot separate these photos and does not know that this occurred. The guide explains, with an example, how to divide the visit folder into two folders before the first count, for example `2026-06-14` and `2026-06-14_b`, and to use the same folders on all computers. The same is necessary if the clock changed more than one time in a visit folder.
- Before the user accepts, the app shows the last photo of the first part, the first photo of the second part, their corrected times, and the number of photos that change. It shows a warning if the corrected times of the two parts overlap.
- The app does not use the file number for the order. A camera can start its numbers again, for example in a new folder after it is switched on. A wrong order would then give wrong times without a warning.
- The corrected time is the camera time plus the difference that is valid for the photo. The app calculates it when it needs it. It saves only the differences and the camera time where the second part starts.
- A photo without a camera time has no corrected time.

### 5.7 GPS position

- The app looks for a position in the EXIF GPS data and in the XMP data of each photo. It saves only "yes" or "no" for each photo. It never saves, shows or exports the position.
- The list of visit folders shows a warning when one photo or more has a position.
- The words are "The app found no position in the standard fields". They never say that there is no position. The visible strip in the photo, or a private field of the camera maker, can also contain a place.
- The guide says two things clearly: "no position found" does not prove that a photo has no position, and this check was not tested with a photo with a position from a real nest camera. The second sentence goes away only after such a test. Treat all photos as sensitive.

### 5.8 Save and power failure

- Each change is one transaction in the database on the internal disk of the computer.
- The app shows "Saved" only after the transaction is complete. Before that, it shows "Saving".
- If a save fails, for example because the disk is full, the app says so, keeps the change on the screen and does not go to the next photo.
- The app saves the last observer, count type, photo root, visit folder and photo before it shows the photo. After a start, it opens at this photo, after the user confirms the name.
- "My work" shows the number of finished photos and of all photos for each camera folder and each visit folder. Only photos that are on the disk now are in these numbers. A camera folder or a visit folder opens at its first photo that is not finished.

### 5.9 Results file

- A results file contains all counts of one observer on this computer for one season. It also contains the time differences with the start of each second difference, the fingerprints, the "position found" marks, the version and the SHA-256 value of the season file, the computer number, a serial number that goes up by one for each results file of this computer, and the date and time.
- Each count in the file has a fingerprint. If some fingerprints are not complete, the app calculates them first.
- The app writes a new file, flushes it to the disk, reads it again and compares the SHA-256 value. Only then does it say that the user can remove the stick.
- The file name is `<season>_<observer>_<date>_<time>.nestcount`. The app never replaces an existing file.
- When the user closes the app and there are changes since the last results file, the app asks to save one.

### 5.10 Combine

The main computer opens one results file or more. It also takes its own counts in the same way. It compares photos by their fingerprint. For each result set, it does this:

| Situation | Action |
| --- | --- |
| No result set for this camera folder, visit folder, observer and count type | Add it. |
| The same content again | Do nothing. |
| A different result set for the same camera folder, visit folder, observer and count type | Show person, date and number of finished photos of both, and ask: keep the old one, use the new one, or join both. |
| Another observer has the same count type for this visit folder | Keep both, and show it in the combine report. |
| The fingerprints are known, but in a folder with another name | Show both names and ask. After "yes", use the name that the main computer already has. |
| The same path has another fingerprint than before | Keep both counts, and show the photo in the combine report. |
| The project number or the season is different | Refuse the file. |
| The season file has another version | Accept the file. Show the photos whose check selection does not agree. |
| The season file has the same version and another SHA-256 value | Refuse the file. Say that two computers were used as the main computer. |
| The time correction of a visit folder is not the same in two result sets: a difference, or the start of the second difference | Show both. The data manager selects the full correction of one set for the CSV file. The app saves the selection. |
| The file is damaged or not complete | Refuse the full file. Change nothing. |
| The file has a newer format than the app knows | Refuse the file and say that a newer app is necessary. |

**Join both.** One person can count one visit folder on two computers. "Join both" keeps the finished photos of the two result sets. If the two sets have different results for the same photo, the app shows the photos and the data manager selects the old or the new result for all of them. The app never joins or replaces without a question.

**Which one is newer?** For two files of the same computer, the higher serial number is newer. For two different computers, the app shows the time of the last count in each file and does not decide, because a computer clock can be wrong. It always warns if the selected set has fewer finished photos.

**Move counts to another observer.** The data manager selects a result set and the correct name. If the correct name already has a result set for this folder and count type, the same question as above appears. The app saves the correction with the computer number, the wrong name, the camera folder, the visit folder and the count type. It uses the correction again for the next file of that computer, and shows this in the combine report.

- A visit folder that is not in the new file does not change.
- A combine is one transaction. Before it, the app makes a copy of the database. "Undo the last combine" restores the results of that time. It does not change the counts that this computer made.
- The combine report lists: added, joined, replaced, moved and refused result sets, double first counts, photos that are not finished, photos with a different fingerprint, and check photos without a check count.
- In the CSV file, all counts of one photo have the same folder and file name, those of the main computer.

### 5.11 CSV file

One line for each species line. One line for each photo with "No birds" or "Not clear". A photo that is not finished has no line. Before the export, the app shows how many photos are not finished.

| Column | Content |
| --- | --- |
| `camera` | Camera folder name |
| `folder` | Visit folder name, with the folders below it if there are any |
| `file_name` | File name |
| `date`, `time` | Corrected time, `YYYY-MM-DD` and `HH:MM:SS` |
| `species` | Scientific name, or `unknown bird`, `no birds`, `not clear` |
| `adults`, `chicks`, `eggs` | A whole number, or empty for "not counted" |
| `observer` | Observer name |
| `note` | Note |
| `camera_date`, `camera_time` | Time of the camera without a correction |
| `count_type` | `first` or `check` |

- "No birds" has the counts 0, 0, 0. "Not clear" has three empty counts.
- The column names and the fixed words are English in both languages.
- The format is RFC 4180 with commas, a header line, UTF-8 without a byte order mark, and CRLF line ends. A field with a comma, a quote or a line end is in quotes.
- The lines are in the order camera, folder, corrected time, file name, count type, observer, species.
- A note that starts with `=`, `+`, `-` or `@` does not change. The guide tells users to import the file into a spreadsheet as text.

**Export for other organizations.**

- `camera` contains only the camera code. If a camera folder name has no `_`, or if two camera folders have the same code, the app asks for a code for each one.
- `folder` contains only the date of the visit folder. A visit folder without a date gets a number, for example `visit 3`.
- `file_name` contains the file name without folders. `note` is empty.
- `observer` is a number that is the same in the full file.
- Before the export, the app shows the first lines and asks the user to look for place names.

### 5.12 Season file

- Only the main computer can change it. Each save gives a new version number and a new file `<season>_v<number>.nestseason`.
- Other computers open it from a USB stick. The app then keeps its own copy. It refuses a file with another project number and asks before it uses an older version.
- Two season files with the same version number and different content are an error. The app says that two computers were used as the main computer.
- Each observer and each species has a random number of 16 bytes. The counts use this number, so a name or key can change. A removed observer or species is hidden, and old counts keep it.
- After a restore of an old backup, the next version number is higher than each version number that the app finds in the results files and in its copies.
- An observer name must be unique. A species has a scientific, an English and a Norwegian name.

### 5.13 Backup

- At each start, the app checks the database, and makes a copy of it. The copies are in the folder `copies` next to the database. If the database is damaged, the app says so, makes no copy and removes no copy.
- The app keeps the copies of the last 10 starts. In addition, it keeps one copy for each of the last 10 days on which it started. Thus many starts in one day do not remove the copies of the days before. There are at most 20 of these copies.
- The copy of a day is the first one of that day. The app makes a copy at its start, so this copy has all counts of the days before. An error that a user makes later on that day cannot be in it, and more starts do not replace it. The last copy of a day would be worse: if a person starts the app only in the morning, their work of that day is only in the first copy of the next day.
- The names of the copies have a number, and the number gives the order of the starts and of the days. The clock of a computer can be wrong after a power failure. A date in the future or in the past is thus only one more day, and it does not make the other copies older or newer. If the clock starts again at the same wrong date each time, the app cannot see the different days. The copies of the last 10 starts then stay.
- The name also has the date and the time of the computer. A day starts at midnight in the time zone of the computer.
- The app makes no copy while it is open. If it stays open for several days, only the day of its start has a copy.
- The copy from before a change of the tables stays in addition to these copies.
- If the app cannot make the copy, for example because the disk is full, the user can count. The start screen, "My work" and the counting screen show a message with the reason. It tells the user to inform the data manager.
- On the main computer, "Save full backup" writes one file with the database and the season file. "Restore" first makes a copy of the current state.
- A backup contains no photos. The app says this.

## 6. Privacy

- The app contains no code that opens a network connection. It has no update check, no error reports and no usage data.
- An error report is a text file that the user saves and reads. It contains the app version, the system version and the technical error. It contains no counts, no notes, and no camera, folder, file or observer names. Paths are replaced.
- The results files, the season file and the backup are not encrypted. The guide says this.
- The name, photos, counts, camera names and places of an organization that uses the app are never in the repository. This includes the code, the test data, the screenshots, the texts, the commit messages and all earlier commits.
- Before each push, a check looks at each new commit, not only at the last state, because the history is public too. It compares all changed texts, file names and commit messages with a private word list. The list is on the computer of the developer and never in the repository. The check stops the push if the list is missing. A person looks at each new picture.

## 7. Screens

| Screen | Content |
| --- | --- |
| Start | Select the season file, the photo root and the observer. Select the language. |
| My work | Cameras and visits of this observer, first count or check count, progress, warnings. |
| Counting | Photo, species lines, state, note, keys, "Saved", name of the observer. |
| Time correction | Photo, camera time, correct time, difference, example. Valid for one visit, all visits, or one part of a visit. |
| Season (main computer) | Species, observers, cameras, work plan, check percentages. |
| Results (main computer) | Combine, combine report, undo, move counts to another observer, CSV export, backup. |
| Help | Key list and version. |

Rules for all screens:

- The language changes without a restart.
- All texts are in one resource file for each language. A test fails if a text is missing in one language.
- The state of a photo has a word and a color. The color alone never gives the information.
- The smallest supported window is 1366 x 768. The photo has at least 60% of the width.
- Text contrast is 4.5 to 1 or more.

## 8. Technical design

### 8.1 Parts

- C# on .NET 10. The screens use Avalonia 12, the same code on both systems.
- SQLite through `Microsoft.Data.Sqlite`, version 10.
- `MetadataExtractor` reads the EXIF and XMP data (Apache 2.0 license).
- .NET 10 has support until 14 November 2028.

The app is self-contained: the .NET runtime is in the folder. There are two packages: a ZIP file for Windows (`win-x64`) and a `.tar.gz` file for Linux (`linux-x64`). Neither package needs an installation.

**Licenses of other parts.** Each package contains the file `THIRD-PARTY-NOTICES.txt` with the name, version and license text of each part from other people, for example .NET, Avalonia and SQLite. The build stops if a part is not in the file.

**Files for one receiver.** The build command can take a folder with extra files and put them in the package, for example a text with the right to use the app. A package for one receiver also contains the source code of its version as a ZIP file. The build output and the extra files are not in the repository. A public release has no extra files, and the build stops if a public release contains them.

Rejected: AppImage, because it needs FUSE 2, which the standard desktop of Ubuntu 24.04 does not have. Rejected: Go with Wails, because its screens use the browser part of the system, which is different on each system.

**Start on Ubuntu.** The user copies the package to the home folder, because Ubuntu does not start Linux programs from a FAT32 stick. It is not sure that a double-click in the file manager starts the program: [file managers can take a modern Linux program for a library](https://bugs.launchpad.net/ubuntu/+source/file/+bug/1747711). Delivery step 1 tests a double-click, "Run as a Program" and the terminal, and the guide describes the way that works.

**Warnings on Windows.** The app has no signature. SmartScreen can show a warning, and Smart App Control can block the app. Delivery step 1 tests both.

### 8.2 Modules

| Module | Task | Depends on |
| --- | --- | --- |
| Rules | Check photo rule, percentage by date, photo states, time correction, combine decisions. Pure functions without a disk, a database or a clock. | Nothing |
| Photo library | Finds folders and photos, reads the time and the "position found" mark, calculates fingerprints, loads pictures ahead. | File system |
| Count store | Saves and reads counts, progress, copies of the database. | Rules, SQLite |
| Exchange | Season file, results file, combine, CSV, full backup. | Rules, count store |
| App service | One interface for all actions of the screens. The screens use nothing else. | All modules above |
| Screens | The screens of section 7. | App service only |

No module except the photo library gets a path to a photo file for opening. This makes the rule "never change a photo" easy to check.

### 8.3 Data

| Table | Main fields |
| --- | --- |
| `season` | project number, season, season file version, content and SHA-256 value |
| `photo` | id, camera folder, visit folder, path, size, change time, fingerprint, camera time, position found, duplicate of |
| `visit` | camera folder, visit folder, saved date, difference in seconds, second difference in seconds and the camera time where it starts (both can be empty) |
| `result` | photo id, observer, count type, state ("No birds", "Not clear", or empty if the species lines decide), note, time of the last change |
| `species_line` | result, species id, adults, chicks, eggs (each one can be empty) |
| `result_set` | camera folder, visit folder, observer, count type, source file, serial number, date, computer number. Only for combined results |
| `combined_result`, `combined_line` | the same fields as `result` and `species_line`, for one result set, with the path and the fingerprint of the photo |
| `combined_visit` | camera folder, visit folder, the time correction of each result set (both differences and the start), the selected correction |
| `correction` | computer number, wrong observer, correct observer, camera folder, visit folder, count type |
| `last_use` | the last observer, count type, photo root, camera folder, visit folder and photo |

- The changes for undo are in the memory and not in the database, because undo works only since the start of the app. A change that is not saved, for example because the disk is full, can then be undone too.
- The combined results are in separate tables, so an undo of a combine cannot change the counts of this computer.
- The database is in the user data folder of the system, not in the app folder and not on a USB stick. A new app version thus finds the counts again. One user account of the system has one database for each season.
- The database uses the WAL journal with `synchronous=FULL`. The [SQLite documentation](https://www.sqlite.org/pragma.html#pragma_synchronous) says that this combination is durable after a power failure.
- Only one copy of the app can use the database at a time. A second start shows a message.
- Migrations have a number. A released migration never changes. Before a migration, the app makes a copy of the database. An older app refuses a newer database.

### 8.4 File formats

The season file and the results file are JSON in UTF-8. Each file has a format name, a format number, the app version, the project number, the content, and the SHA-256 value of the content.

The app does not trust these files. It checks the size (200 MB or less), the format, all numbers, all lengths and all references before it uses them. A path in a file that is absolute or contains `..` makes the file incorrect.

### 8.5 Public interface

These parts can break users when they change. Their changes decide the version number:

- the check photo rule of section 5.4,
- the season file, the results file and the backup file,
- the columns and fixed words of the CSV file,
- the database.

The app reads all older formats since version 0.1.0. The check photo rule never changes inside a season.

### 8.6 Photos in memory

The app loads the next photos ahead and keeps about 10 decoded photos. One photo of 3 megapixels needs about 12 MB of memory. All reading and decoding is outside the screen thread.

## 9. Quality targets

The two reference computers have 8 GB of memory. One has Windows 11, one has Ubuntu 24.04. Each report names the computer and says if it is real or virtual.

| Target | Value | How we measure it |
| --- | --- | --- |
| Next photo | Visible in 100 ms or less in 95% of cases, at 3 photos a second | Timer in a test build with 3,000 photos on a USB disk |
| Save | "Saved" in 100 ms or less in 95% of cases on an internal SSD | Timer in a test build |
| Start | Ready in 5 seconds or less with 40,000 photos in the database | Timer, 5 cold starts |
| Memory | 1 GB or less after 1 hour of counting | System monitor |
| Fingerprints | A camera with 3,300 photos of 1 MB in 5 minutes or less on a USB 3 disk | Timer |
| Combine | 3 results files with 40,000 photos in 30 seconds or less | Test with generated data |
| CSV | 40,000 photos in 10 seconds or less | Test with generated data |
| Lost counts | 0 changes marked "Saved" are lost in 200 hard stops | Power failure test, section 10 |
| Changed photos | 0 | Fingerprint of all test photos before and after the full test |
| Network | 0 connections | System record of network calls on both systems |
| Package | 120 MB or less for each system | A check in the build |

These values are targets. None is measured yet.

## 10. Tests

Tests use these seams:

1. **App service.** Most tests are here, with a real SQLite file, a real folder with small test photos and a fake clock. They cover counting, undo, progress, time correction, check counts, results files, combine, CSV and backup. Two app services with two folders act as two computers.
2. **Rules**, as pure functions. Property tests check the rule for check photos, the combine decisions and the examples of section 5.4.
3. **Screens**, with the headless test platform of Avalonia. A small number of tests: count with the keys, a fast key before the photo is visible, language change, combine question.
4. **The packages**, on real or virtual computers with Windows 11 and Ubuntu 24.04: start from a folder without administrator rights, open photos, count, close and start again.

Necessary cases that are easy to miss:

- The same file name in three folders of one camera.
- A renamed camera folder on one of two computers: the check photos stay the same.
- A percentage change in the middle of the season: earlier visit folders do not change.
- A visit folder without a date in its name.
- `Shift` and `A` on an empty box, on 0 and on 1.
- "No birds" on a photo that has species lines.
- A full disk, and a USB stick that is removed during a save of a results file.
- A results file that is cut in the middle, that has a wrong SHA-256 value, or that has a path with `..`.
- The same results file two times, and an older file after a newer one.
- One person who counted the two halves of one visit folder on two computers.
- Two cameras with a visit folder of the same date.
- A folder that has another name on the second computer: no photo appears two times in the CSV file.
- Counts with the wrong name, moved to the correct name, and then a second results file from the same computer.
- The export for other organizations: a test looks for each camera folder name, observer name and note in the file.
- A note with a comma, a quote, a line end and `æøå`, read again by R.
- Each letter that the app uses itself, as a species key: the season screen shows the message and does not save the key.
- A visit folder where the clock goes one hour forward: only the photos from the selected photo to the end change, also in the CSV file and after a combine. A visit folder where the clock starts again in 2020: the app proposes the correct limit, only the photos with the old year change, and they come after the other photos in the CSV file. Two parts with corrected times that overlap show the warning.
- A photo without EXIF data, with a time of zero, and with a GPS position in EXIF or XMP.
- A folder path with spaces and `æøå`, and a path longer than 260 characters on Windows.
- The system language is Norwegian. Numbers and dates in all files stay the same.

**Power failure test.** A virtual computer stops hard at a random moment during fast counting, 200 times. After each start, a script compares the counts with the list of changes that the app marked as "Saved". A virtual computer does not show if a real disk really writes its data. Thus a user also switches off a real computer during a count.

**Test photos.** A script makes JPEG photos of 3 megapixels with sample EXIF data. Real photos come from sources with a free license or a clear permission, with the source in a list. One photo is from the same type of camera, without a position. We found no free photo of this type with a position, so the tests add sample positions to made photos. No photo of a user of the app is in the tests.

**CSV and R.** A test script in R reads the CSV file and compares the column types, the number of lines and the sums with the expected values.

## 11. Delivery steps

Each step ends with something that the client can try.

| Step | Content | Finished when |
| --- | --- | --- |
| 1. First start | A small app that opens a camera folder and shows the photos with the keyboard, with the camera time. Two packages. | The app starts from a folder on Windows 11 and on Ubuntu 24.04. The report says which computers were real and which were virtual. |
| 2. Counting | Species lines, all keys, states, notes, undo, save, progress, continue. | The client counts a folder, stops the computer during a count and finds all saved counts. |
| 3. Lists, time correction and two languages | Season file, species, observers, GPS warning, time correction, English and Norwegian. | The client changes a list, corrects a clock and accepts the Norwegian words. |
| 4. Check counts | Work plan, check photos, blind count, copy of the check photos. | Two computers without a network select the same photos. |
| 5. Combine, CSV and backup | Results files, combine, replace, undo, CSV, export for others, full backup. | Files of three people are combined, and R reads the CSV file. |
| 6. Full test and guide | 40,000 photos, network record, guide in two languages, corrections. | The client does a trial with real photos on their own computers. |

## 12. Confirmed points

The client confirmed these points: the CSV columns, the three more columns at the end, the difference between empty and 0, no notice to the first counter about check photos, the check of person, date and number of photos before a replacement, no password, the keys `D` (copy species lines), `N` (next photo that is not finished) and `X` (unknown bird), the message for a key that the app uses itself, the time correction for one part of a visit folder with the two cases that the app cannot solve, and the list of section 2 "Not in version 1".

These points are our choices. The client can change them when they try the step:

| No. | Point | Choice | Step |
| --- | --- | --- | --- |
| 1 | `Shift` and `A` on 1 | The box becomes 0, not empty. `Ctrl` and `Z` makes it empty again | 2 |
| 2 | "No birds" when the photo has lines | The app asks before it removes the lines | 2 |
| 3 | A species with three empty boxes | The photo is not finished | 2 |
| 4 | A visit folder without a date in its name | It uses the first percentage of the season | 4 |
| 5 | A photo that is two times on the disk | The user selects which one counts | 4 |
| 6 | A species key on a photo with "No birds" or "Not clear" | The state ends, and the line is added | 2 |
| 7 | `N` after the last photo | The search continues at the first photo | 2 |
| 8 | A larger photo, and then the next photo | The next photo shows complete, so that no bird at its side is missed | 2 |
| 9 | "No birds" for a photo that the app cannot show | Not possible, because nobody saw the photo | 2 |
| 10 | A camera folder or a visit folder that the user opens | It opens at the first photo that is not finished, and not at the photo that was open there before | 2 |
| 11 | The numbers of the progress | They contain only the photos that are on the disk now | 2 |
| 12 | The copy that stays for a day | The first one of that day | 2 |
| 13 | A copy of the database is not possible | The user can count, and a message tells them to inform the data manager | 2 |

## 13. Risks

- **The app does not start on a computer of the client.** Smart App Control on Windows or a changed Ubuntu can stop it. Delivery step 1 tests this before the other parts exist.
- **The photos of the client are different from the test photos.** The time or the position can be in other fields. Some nest cameras can also change to summer time by themselves, so one difference is then not correct for a full visit. The two parts of section 5.6 solve this for one change that goes forward. In step 1, the client compares the time in the app with the strip in the photo.
- **Avalonia on Ubuntu 24.04.** Its makers give "best effort" support and do not test each release on it. We test each delivery step on it.
- **A disk that says "written" too early.** A cheap disk can lose data after a power failure, also with correct software. The copies of section 5.13 and the results files limit the damage.
- **Wrong name.** A person can count with the name of another person. The app shows the name on each screen, and the data manager can move the counts.
- **Two main computers.** Two people can change the season file at the same time. The app finds this, but it cannot combine two season files.

## 14. Decisions to record as ADRs

1. C# with Avalonia, self-contained packages without an installer.
2. The check photo rule with the project number and the fingerprint.
3. SQLite on the internal disk with WAL and `synchronous=FULL`, and separate tables for combined results.
4. JSON files with a format number for the exchange by USB stick.
5. Semantic versions. The public interface of section 8.5 decides what is a breaking change.
