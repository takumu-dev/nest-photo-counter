"""Makes the packages for Windows and Linux in the folder "out".

    package.py                          the two packages
    package.py --public-release         the same, and only from a commit without other changes
    package.py --extra-files FOLDER     packages for one receiver: with the files of the folder and
                                        with the source code of the commit

Each package contains the .NET runtime and the licenses of all parts from other people.
"""

import argparse
import io
import json
import subprocess
import sys
import tarfile
import tempfile
import xml.etree.ElementTree as ElementTree
import zipfile
from collections import defaultdict
from pathlib import Path

import dotnet

ROOT = dotnet.ROOT
APP = "nest-photo-counter"
PROJECT = ROOT / "src" / "NestPhotoCounter.App"
SYSTEMS = ("win-x64", "linux-x64")
MAXIMUM_BYTES = 120 * 1000 * 1000
NOTICES = "THIRD-PARTY-NOTICES.txt"

# These parts have no license file in their own package. A person took the text from the source of
# the part, and put it in the folder "licenses".
TEXTS = {
    "Avalonia": ["Avalonia"],
    "Avalonia.Desktop": ["Avalonia"],
    "Avalonia.Fonts.Inter": ["Avalonia", "Inter"],
    "Avalonia.FreeDesktop": ["Avalonia"],
    "Avalonia.FreeDesktop.AtSpi": ["Avalonia"],
    "Avalonia.HarfBuzz": ["Avalonia"],
    "Avalonia.Native": ["Avalonia"],
    "Avalonia.Remote.Protocol": ["Avalonia"],
    "Avalonia.Skia": ["Avalonia"],
    "Avalonia.Themes.Fluent": ["Avalonia"],
    "Avalonia.Win32": ["Avalonia"],
    "Avalonia.X11": ["Avalonia"],
    "MetadataExtractor": ["MetadataExtractor"],
    "MicroCom.Runtime": ["MicroCom.Runtime"],
    "Microsoft.Data.Sqlite": ["Microsoft.Data.Sqlite"],
    "Microsoft.Data.Sqlite.Core": ["Microsoft.Data.Sqlite"],
    "SQLitePCLRaw.bundle_e_sqlite3": ["SQLitePCLRaw"],
    "SQLitePCLRaw.core": ["SQLitePCLRaw"],
    "SQLitePCLRaw.lib.e_sqlite3": ["SQLitePCLRaw", "SQLite"],
    "SQLitePCLRaw.provider.e_sqlite3": ["SQLitePCLRaw"],
    "Tmds.DBus.Protocol": ["Tmds.DBus.Protocol"],
    "XmpCore": ["XmpCore"],
}


class PackageError(Exception):
    """The package would not be correct, so there is none."""


def git(*arguments: str) -> bytes:
    result = subprocess.run(["git", *arguments], cwd=ROOT, capture_output=True)
    if result.returncode != 0:
        raise PackageError(f"git {arguments[0]}: {result.stderr.decode(errors='replace').strip()}")
    return result.stdout


def read_version() -> str:
    version = ElementTree.parse(ROOT / "Directory.Build.props").findtext("PropertyGroup/Version")
    if not version:
        raise PackageError("Directory.Build.props has no version.")
    return version


def license_text(name: str, folder: Path, texts: Path) -> str:
    files = sorted(
        file
        for file in (folder.iterdir() if folder.is_dir() else [])
        if file.name.upper().startswith(("LICENSE", "THIRD-PARTY-NOTICES"))
    ) or [texts / f"{text}.txt" for text in TEXTS.get(name, [])]
    contents = [file.read_text(encoding="utf-8-sig").strip() for file in files]
    if not all(contents) or not contents:
        raise PackageError(
            f"There is no license text for {name}. Find it at the source of the part, put it in"
            " the folder licenses, and add the part to tools/package.py."
        )
    return "\n\n".join(contents)


def make_notices(deps: dict, packages: Path, texts: Path) -> str:
    """Gives the name, version and license text of each part that is in the program."""
    same_text = defaultdict(list)
    for part in deps["targets"][deps["runtimeTarget"]["name"]]:
        if deps["libraries"][part]["type"] == "project":
            continue
        name, version = part.removeprefix("runtimepack.").split("/")
        folder = packages / name.lower() / version
        shown = ".NET" if part.startswith("runtimepack.") else name
        same_text[license_text(name, folder, texts)].append(f"{shown} {version}")
    line = "=" * 80
    chapters = [
        "\n".join([line, *names, line, "", text]) for text, names in same_text.items()
    ]
    head = "This app contains the parts below from other people. Each part has its own license."
    return "\n\n\n".join([head, *chapters]) + "\n"


def publish(system: str, target: Path) -> str:
    """Builds the program into a folder, and gives the license texts of its parts."""
    dotnet.run(
        *("publish", str(PROJECT), "--no-restore", "--configuration", "Release"),
        *("--runtime", system, "--self-contained", "--output", str(target)),
        *("-p:PublishSingleFile=true", "-p:DebugType=none"),
    )
    # Files for developers. The largest one has more than 80 MB.
    for file in [*target.glob("*.pdb"), *target.glob("*.xml")]:
        file.unlink()
    deps = PROJECT / "bin" / "Release" / "net10.0" / system / f"{APP}.deps.json"
    assets = json.loads((PROJECT / "obj" / "project.assets.json").read_text(encoding="utf-8"))
    (packages,) = assets["packageFolders"]
    return make_notices(
        json.loads(deps.read_text(encoding="utf-8")), Path(packages), ROOT / "licenses"
    )


def add_files(files: dict[str, bytes], more: dict[str, bytes]) -> None:
    for name, content in more.items():
        if name.casefold() in map(str.casefold, files):
            raise PackageError(f"The package already contains a file {name}.")
        files[name] = content


def read_folder(folder: Path) -> dict[str, bytes]:
    files = {
        file.relative_to(folder).as_posix(): file.read_bytes()
        for file in sorted(folder.rglob("*"))
        if file.is_file()
    }
    if not files:
        raise PackageError(f"The folder {folder} contains no files.")
    return files


def write_package(target: Path, folder: str, files: dict[str, bytes]) -> None:
    target.parent.mkdir(exist_ok=True)
    if target.suffix == ".zip":
        with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED) as archive:
            for name, content in files.items():
                archive.writestr(f"{folder}/{name}", content)
    else:
        with tarfile.open(target, "w:gz", compresslevel=6) as archive:
            for name, content in files.items():
                entry = tarfile.TarInfo(f"{folder}/{name}")
                entry.size = len(content)
                # Windows has no permission to start a program, so this sets it here.
                entry.mode = 0o755 if name == APP else 0o644
                archive.addfile(entry, io.BytesIO(content))
    if target.stat().st_size > MAXIMUM_BYTES:
        target.unlink()
        raise PackageError(f"{target.name} is larger than {MAXIMUM_BYTES // 1000 // 1000} MB.")


def make_package(system: str, version: str, extra: dict[str, bytes]) -> Path:
    with tempfile.TemporaryDirectory() as folder:
        notices = publish(system, Path(folder))
        files = read_folder(Path(folder))
    add_files(files, {NOTICES: notices.encode()})
    add_files(files, extra)
    receiver = "-private" if extra else ""
    ending = "zip" if system.startswith("win") else "tar.gz"
    target = ROOT / "out" / f"{APP}-{version}-{system}{receiver}.{ending}"
    write_package(target, f"{APP}-{version}", files)
    return target


def main(arguments: list[str]) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--public-release", action="store_true")
    parser.add_argument("--extra-files", type=Path, metavar="FOLDER")
    options = parser.parse_args(arguments)
    if options.public_release and options.extra_files:
        raise PackageError("A public release cannot contain extra files.")
    if (options.public_release or options.extra_files) and git("status", "--porcelain"):
        raise PackageError("Commit your changes first. The package must agree with its commit.")

    version = read_version()
    extra: dict[str, bytes] = {}
    if options.extra_files:
        extra = read_folder(options.extra_files)
        source = f"{APP}-{version}-source"
        code = git("archive", "--format=zip", f"--prefix={source}/", "HEAD")
        add_files(extra, {f"{source}.zip": code})

    dotnet.run("restore", "--locked-mode")
    for system in SYSTEMS:
        target = make_package(system, version, extra)
        print(f"{target.relative_to(ROOT).as_posix()}: {target.stat().st_size / 1e6:.0f} MB")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main(sys.argv[1:]))
    except PackageError as error:
        sys.exit(f"There is no package. {error}")
