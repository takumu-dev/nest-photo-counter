"""Tests of the package command. A small script takes the place of the .NET SDK."""

import io
import json
import os
import shutil
import sys
import tarfile
import unittest
import zipfile
from pathlib import Path

from repository import ROOT, RepositoryTest, run

FAKE_DOTNET = """
import json, pathlib, sys
arguments = sys.argv[1:]
if arguments[0] == "publish":
    option = lambda name: arguments[arguments.index(name) + 1]
    system, target = option("--runtime"), pathlib.Path(option("--output"))
    app = "nest-photo-counter" + (".exe" if system == "win-x64" else "")
    for name in (app, "library.dll", "library.pdb"):
        (target / name).write_text(f"{name} for {system}")
    build = pathlib.Path(arguments[1]) / "bin" / "Release" / "net10.0" / system
    build.mkdir(parents=True)
    runtime = f"runtimepack.Microsoft.NETCore.App.Runtime.{system}/10.0.1"
    types = {"nest-photo-counter/7.8.9": "project", runtime: "runtimepack"}
    types |= {name: "package" for name in PARTS}
    target_name = f".NETCoreApp,Version=v10.0/{system}"
    deps = {
        "runtimeTarget": {"name": target_name},
        "targets": {".NETCoreApp,Version=v10.0": {}, target_name: {name: {} for name in types}},
        "libraries": {name: {"type": value} for name, value in types.items()},
    }
    (build / "nest-photo-counter.deps.json").write_text(json.dumps(deps))
"""


class PackageTest(RepositoryTest):
    def setUp(self) -> None:
        super().setUp()
        shutil.copytree(ROOT / "tools", self.clone / "tools", ignore=lambda *_: ["__pycache__"])
        packages = self.base / "packages"
        for name in ("win-x64", "linux-x64"):
            self.add_part(packages, f"Microsoft.NETCore.App.Runtime.{name}/10.0.1", "Text of .NET")
        self.add_part(packages, "Part.With.File/1.2.3", "Text of the part with a file")
        self.add_part(packages, "MicroCom.Runtime/4.5.6", None)
        assets = self.clone / "src" / "NestPhotoCounter.App" / "obj" / "project.assets.json"
        assets.parent.mkdir(parents=True)
        assets.write_text(json.dumps({"packageFolders": {str(packages): {}}}), encoding="utf-8")
        self.use_parts("Part.With.File/1.2.3", "MicroCom.Runtime/4.5.6")
        version = "<Project><PropertyGroup><Version>7.8.9</Version></PropertyGroup></Project>"
        (self.clone / "Directory.Build.props").write_text(version)
        (self.clone / ".gitignore").write_text("bin/\nobj/\nout/\n__pycache__/\n")
        self.commit("licenses/MicroCom.Runtime.txt", "Text from the folder licenses")

    def add_part(self, packages: Path, name: str, text: str | None) -> None:
        folder = packages / name.lower()
        folder.mkdir(parents=True)
        if text:
            (folder / "LICENSE.TXT").write_text(text)

    def use_parts(self, *parts: str) -> None:
        script = self.base / "fake_dotnet.py"
        script.write_text(f"PARTS = {parts!r}\n{FAKE_DOTNET}", encoding="utf-8")
        self.program(self.base / "bin", "dotnet", script)

    def package(self, *options: str) -> tuple[int, str]:
        path = f"{self.base / 'bin'}{os.pathsep}{os.environ['PATH']}"
        command = [sys.executable, "tools/package.py", *options]
        result = run(*command, cwd=self.clone, variables={"PATH": path})
        return result.returncode, result.stderr

    def packages(self) -> list[str]:
        return sorted(file.name for file in self.clone.glob("out/*"))

    def assert_stops(self, text: str, *options: str) -> None:
        code, error = self.package(*options)
        self.assertNotEqual(code, 0)
        self.assertIn(text, error)
        self.assertEqual(self.packages(), [])

    def windows_files(self, name: str) -> dict[str, bytes]:
        with zipfile.ZipFile(self.clone / "out" / name) as archive:
            return {file: archive.read(file) for file in archive.namelist()}

    def test_one_command_makes_both_packages(self) -> None:
        self.assertEqual(self.package(), (0, ""))

        linux = "nest-photo-counter-7.8.9-linux-x64.tar.gz"
        windows = "nest-photo-counter-7.8.9-win-x64.zip"
        self.assertEqual(self.packages(), [linux, windows])
        folder = "nest-photo-counter-7.8.9"
        files = self.windows_files(windows)
        self.assertEqual(
            sorted(files),
            [
                f"{folder}/THIRD-PARTY-NOTICES.txt",
                f"{folder}/library.dll",
                f"{folder}/nest-photo-counter.exe",
            ],
        )
        self.assertEqual(files[f"{folder}/library.dll"], b"library.dll for win-x64")
        with tarfile.open(self.clone / "out" / linux) as archive:
            modes = {entry.name: entry.mode for entry in archive}
            self.assertEqual(modes[f"{folder}/nest-photo-counter"], 0o755)
            self.assertEqual(modes[f"{folder}/library.dll"], 0o644)
            self.assertIn(f"{folder}/THIRD-PARTY-NOTICES.txt", modes)

    def test_the_notices_have_the_name_version_and_license_of_each_part(self) -> None:
        self.assertEqual(self.package(), (0, ""))

        files = self.windows_files("nest-photo-counter-7.8.9-win-x64.zip")
        notices = files["nest-photo-counter-7.8.9/THIRD-PARTY-NOTICES.txt"].decode()
        for text in (
            ".NET 10.0.1",
            "Text of .NET",
            "Part.With.File 1.2.3",
            "Text of the part with a file",
            "MicroCom.Runtime 4.5.6",
            "Text from the folder licenses",
        ):
            self.assertIn(text, notices)
        self.assertNotIn("nest-photo-counter 7.8.9", notices)

    def test_a_part_without_a_license_text_stops_the_build(self) -> None:
        self.add_part(self.base / "packages", "New.Part/1.0.0", None)
        self.use_parts("MicroCom.Runtime/4.5.6", "New.Part/1.0.0")

        self.assert_stops("no license text for New.Part")

    def test_an_empty_license_file_stops_the_build(self) -> None:
        (self.clone / "licenses" / "MicroCom.Runtime.txt").write_text("\n")

        self.assert_stops("no license text for MicroCom.Runtime")

    def test_a_package_for_one_receiver_has_the_extra_files_and_the_source(self) -> None:
        extra = self.base / "extra"
        (extra / "texts").mkdir(parents=True)
        (extra / "RIGHT-TO-USE.txt").write_text("You can use it.")
        (extra / "texts" / "more.txt").write_text("More.")

        self.assertEqual(self.package("--extra-files", str(extra)), (0, ""))

        windows = "nest-photo-counter-7.8.9-win-x64-private.zip"
        linux = "nest-photo-counter-7.8.9-linux-x64-private.tar.gz"
        self.assertEqual(self.packages(), [linux, windows])
        files = self.windows_files(windows)
        folder = "nest-photo-counter-7.8.9"
        self.assertEqual(files[f"{folder}/RIGHT-TO-USE.txt"], b"You can use it.")
        self.assertEqual(files[f"{folder}/texts/more.txt"], b"More.")
        source = "nest-photo-counter-7.8.9-source"
        with zipfile.ZipFile(io.BytesIO(files[f"{folder}/{source}.zip"])) as archive:
            text = archive.read(f"{source}/licenses/MicroCom.Runtime.txt")
        self.assertEqual(text, b"Text from the folder licenses")

    def test_a_public_release_with_extra_files_is_an_error(self) -> None:
        extra = self.base / "extra"
        extra.mkdir()
        (extra / "RIGHT-TO-USE.txt").write_text("You can use it.")

        self.assert_stops("cannot contain extra", "--public-release", "--extra-files", str(extra))

    def test_an_empty_folder_of_extra_files_is_an_error(self) -> None:
        (self.base / "extra").mkdir()

        self.assert_stops("contains no files", "--extra-files", str(self.base / "extra"))

    def test_an_extra_file_cannot_replace_a_file_of_the_app(self) -> None:
        extra = self.base / "extra"
        extra.mkdir()
        (extra / "Library.dll").write_text("other")

        self.assert_stops("already contains", "--extra-files", str(extra))

    def test_a_release_needs_a_commit_without_other_changes(self) -> None:
        self.assertEqual(self.package("--public-release"), (0, ""))
        shutil.rmtree(self.clone / "out")
        (self.clone / "new.txt").write_text("Not in the commit.")
        extra = self.base / "extra"
        extra.mkdir()
        (extra / "a.txt").write_text("a")

        self.assert_stops("Commit your changes", "--public-release")
        self.assert_stops("Commit your changes", "--extra-files", str(extra))

    def test_a_package_that_is_too_large_is_an_error(self) -> None:
        tool = self.clone / "tools" / "package.py"
        text = tool.read_text(encoding="utf-8")
        self.assertIn("120 * 1000 * 1000", text)
        tool.write_text(text.replace("120 * 1000 * 1000", "100"), encoding="utf-8")

        self.assert_stops("is larger than")


if __name__ == "__main__":
    unittest.main()
