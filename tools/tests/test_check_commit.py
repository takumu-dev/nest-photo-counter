"""Tests of the check of one commit. A small script takes the place of all checks."""

import os
import shutil
import sys
import unittest
from pathlib import Path

from repository import ROOT, RepositoryTest, run

# Passes only if the file "good.txt" is in the copy, and counts its runs outside the copy.
CHECK = """
import os, pathlib, sys
with open(os.environ["RUNS"], "a") as runs:
    runs.write(os.getcwd() + "\\n")
sys.exit(0 if pathlib.Path("good.txt").exists() else 1)
"""
FAKE_GH = """
import os, sys
with open(os.environ["CALLS"], "a") as calls:
    calls.write(" ".join(sys.argv[1:]) + "\\n")
"""


class CheckCommitTest(RepositoryTest):
    def setUp(self) -> None:
        super().setUp()
        self.runs = self.base / "runs.txt"
        self.calls = self.base / "calls.txt"
        (self.base / "fake_gh.py").write_text(FAKE_GH)
        self.program(self.base / "bin", "gh", self.base / "fake_gh.py")
        (self.clone / "tools").mkdir()
        shutil.copy(ROOT / "tools" / "check_commit.py", self.clone / "tools")
        self.commit("tools/check.py", CHECK)

    def check(self, *arguments: str) -> int:
        variables = {
            "PATH": f"{self.base / 'bin'}{os.pathsep}{os.environ['PATH']}",
            "RUNS": str(self.runs),
            "CALLS": str(self.calls),
            # Git gives such variables to a hook.
            "GIT_DIR": str(self.base / "wrong"),
        }
        command = [sys.executable, "tools/check_commit.py", *arguments]
        return run(*command, cwd=self.clone, variables=variables).returncode

    def lines(self, file: Path) -> list[str]:
        return file.read_text().splitlines() if file.exists() else []

    def test_a_file_that_is_not_in_the_commit_does_not_help(self) -> None:
        (self.clone / "good.txt").write_text("not in the commit")

        self.assertNotEqual(self.check(), 0)

    def test_a_commit_that_passed_is_not_checked_again(self) -> None:
        self.commit("good.txt", "good")

        self.assertEqual(self.check(), 0)
        self.assertEqual(self.check("HEAD"), 0)

        self.assertEqual(len(self.lines(self.runs)), 1)

    def test_a_commit_that_failed_is_checked_again(self) -> None:
        self.assertNotEqual(self.check(), 0)
        self.assertNotEqual(self.check(), 0)

        self.assertEqual(len(self.lines(self.runs)), 2)

    def test_the_copy_is_deleted_after_the_check(self) -> None:
        self.check()

        (copy,) = self.lines(self.runs)
        self.assertNotEqual(Path(copy), self.clone)
        self.assertFalse(Path(copy).exists())

    def test_the_result_goes_to_the_server_only_with_the_option(self) -> None:
        bad = self.git("rev-parse", "HEAD").strip()
        self.commit("good.txt", "good")
        good = self.git("rev-parse", "HEAD").strip()

        self.check(good)
        self.assertEqual(self.lines(self.calls), [])
        self.assertEqual(self.check(good, "--report"), 0)
        self.assertNotEqual(self.check(bad, "--report"), 0)

        first, second = self.lines(self.calls)
        for commit, state, line in ((good, "success", first), (bad, "failure", second)):
            self.assertIn(f"statuses/{commit}", line)
            self.assertIn("context=Local checks", line)
            self.assertIn(f"state={state}", line)

    def test_the_hook_stops_the_push_of_a_commit_that_fails(self) -> None:
        shutil.copy(ROOT / "tools" / "private_words.py", self.clone / "tools")
        hook = self.clone / ".githooks" / "pre-push"
        hook.parent.mkdir()
        hook.write_bytes((ROOT / ".githooks" / "pre-push").read_bytes())
        hook.chmod(0o755)
        self.commit("bad.txt", "bad")
        run("git", "init", "--quiet", "--bare", str(self.base / "server.git"), cwd=self.base)
        (self.base / "words.txt").write_text("Hidden Harbour\n")
        self.git("config", "privatewords.file", str(self.base / "words.txt"))
        self.git("config", "core.hooksPath", ".githooks")
        self.git("remote", "add", "origin", str(self.base / "server.git"))
        push = ["git", "push", "origin", "main"]
        variables = {"RUNS": str(self.runs)}

        self.assertNotEqual(run(*push, cwd=self.clone, variables=variables).returncode, 0)
        self.commit("good.txt", "good")
        self.assertEqual(run(*push, cwd=self.clone, variables=variables).returncode, 0)
        self.git("push", "origin", "--delete", "main")
        self.assertEqual(len(self.lines(self.runs)), 2)


if __name__ == "__main__":
    unittest.main()
