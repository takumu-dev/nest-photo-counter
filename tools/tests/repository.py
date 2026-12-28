"""A small repository in a new folder, for the tests of the tools."""

import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def run(
    *command: str, cwd: Path, variables: dict[str, str] | None = None
) -> subprocess.CompletedProcess[str]:
    # Git sets variables for its hooks. They would point these commands to the wrong repository.
    environment = {name: value for name, value in os.environ.items() if not name.startswith("GIT_")}
    return subprocess.run(
        command,
        cwd=cwd,
        env=environment | (variables or {}),
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
    )


class RepositoryTest(unittest.TestCase):
    def setUp(self) -> None:
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.base = Path(folder.name)
        self.clone = self.base / "clone"
        run("git", "init", "--quiet", "--initial-branch=main", str(self.clone), cwd=self.base)
        self.git("config", "user.name", "tester")
        self.git("config", "user.email", "tester@example.com")
        self.git("config", "commit.gpgsign", "false")
        self.git("config", "core.autocrlf", "false")

    def git(self, *arguments: str) -> str:
        result = run("git", *arguments, cwd=self.clone)
        self.assertEqual(result.returncode, 0, result.stderr)
        return result.stdout

    def commit(self, name: str, content: str | bytes, message: str = "docs: add a file") -> None:
        path = self.clone / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content if isinstance(content, bytes) else content.encode())
        self.git("add", "--all")
        self.git("commit", "--quiet", "-m", message)

    def program(self, folder: Path, name: str, script: Path) -> None:
        """Makes a program that starts a Python script, for the system of this computer."""
        folder.mkdir(exist_ok=True)
        if os.name == "nt":
            text = f'@"{sys.executable}" -X utf8 "{script}" %*\n'
            (folder / f"{name}.cmd").write_text(text, encoding="utf-8")
        else:
            (folder / name).write_text(f'#!/bin/sh\nexec "{sys.executable}" "{script}" "$@"\n')
            (folder / name).chmod(0o755)
