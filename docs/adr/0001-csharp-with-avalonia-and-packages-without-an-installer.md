# C# with Avalonia, and packages without an installer

People use the app at field stations, on computers with Windows 11 and Ubuntu 24.04, without a
network and frequently without administrator rights. The app must show large photos quickly, work
with the keyboard only, and look the same on both systems.

The app uses C# on .NET 10 with Avalonia 12. Avalonia draws all controls itself, so one code gives
the same screens on both systems. Its test platform can press keys in the real window without a
screen, which makes tests of the keyboard possible.

There is one package for each system: a ZIP file for Windows and a `.tar.gz` file for Linux. The
user extracts the package and starts the program from the folder. The package contains the .NET
runtime, so nothing else is necessary.

## Options that we did not choose

- **Go with Wails.** Its screens use the browser part of the system. This part is different on each
  system, and an old Linux can miss it.
- **AppImage.** It needs FUSE 2, which the standard desktop of Ubuntu 24.04 does not have.
- **An installer.** It frequently needs administrator rights, and it changes the computer.
- **A smaller program without unused code (trimming).** It can remove code that Avalonia finds only
  at run time. A package of about 45 MB is small enough.

## Results

- The makers of Avalonia do not test each release on Ubuntu 24.04. Thus each release of this app
  needs a test on that system.
- The app has no signature. Windows can show a warning or block the app at the first start.
- Ubuntu does not start a program from a FAT32 USB stick. The user must copy the package to the
  computer first.
- A security correction of .NET reaches the users only with a new package. .NET 10 has support until
  14 November 2028.
- The build uses the same culture on each computer (`InvariantGlobalization`). Linux then needs no
  ICU library, and dates and numbers do not depend on the system language. The app must thus bring
  its own rules for a text that needs a language.
