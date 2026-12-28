# Code rules

A tool checks each rule when this is possible. The configuration files are then the exact rule, and
this document only gives the reason. The other rules are here in full.

| Subject  | Rule                                                              |
| -------- | ----------------------------------------------------------------- |
| Version  | .NET 10 and C# 14, Python 3.12 or newer for the tools             |
| Format   | `dotnet format` with `.editorconfig`                              |
| Analysis | All .NET analysis rules, and each warning is an error             |
| Packages | Exact versions in `Directory.Packages.props`, and lock files      |
| Tests    | xUnit, and the test platform of Avalonia that needs no screen     |
| Tools    | Python with its standard library only                             |

## Code

- **Warnings stop the build.** The format check, the static analysis and the compiler are strict
  from the first line of code. It is much more work to turn them on later.
- **Suppress one finding, not a rule.** A suppression gives its reason. Only `.editorconfig` turns a
  rule off for a full folder, with the reason in a comment.
- **Few public types.** The app service and its results are public. All other types of the core are
  internal, so that the compiler stops a screen that goes around the app service.
- **Expected failures are not errors.** One photo that is damaged, or that the app cannot read, is
  normal. The app tells the user and continues. An error of the disk is an exception that reaches the
  user, because the app would show wrong results without a message.
- **No fixed dates and numbers of a system language.** The build uses the same culture on each
  computer.
- **Comments say why, not what.** Write comments and documents in simple English: short sentences,
  active voice, one meaning for each word. Names in code use American spelling and the words of the
  [glossary](../GLOSSARY.md).
- **Few dependencies.** Before you add one, check its license, its maintenance and its real source.
  Each package of the app must contain the license text of each part.

## Photos

- **The app never changes a photo.** Only the class `PhotoLibrary` opens photos, and only for
  reading. The path of the file on the disk is not public.
- Work with files is never on the screen thread.

## Screens

- All texts are in one place, so that a person can check them without the code.
- The screens use only the app service.
- The app opens no network connection.

## Tests

- Write the test first, and see it fail.
- Test through the app service with a real folder, or through the window with keys and the mouse.
- The name of a test is a sentence that says what holds.
- A test does not depend on other tests or on the internet.
- A corrected error gets a test that fails without the correction.
- Test photos are drawings from `tests/NestPhotoCounter.TestPhotos`, or real photos with a free
  license and an entry in `SOURCES.md`. No photo of a user of the app is in the repository. A person
  looks at each new picture before it becomes public.
