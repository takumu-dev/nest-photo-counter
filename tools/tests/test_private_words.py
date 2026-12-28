"""Tests of the check that stops a push with a private word. The words here are samples."""

import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WORDS = "# A comment line is not a word.\n\nHidden Harbour\nBjørnøy\n"
PRIVATE_LINE = "The photos come from Hidden Harbour.\n"


def run(*command: str, cwd: Path) -> subprocess.CompletedProcess[str]:
    # Git sets variables for its hooks. They would point these commands to the wrong repository.
    environment = {name: value for name, value in os.environ.items() if not name.startswith("GIT_")}
    return subprocess.run(
        command, cwd=cwd, env=environment, capture_output=True, text=True, encoding="utf-8"
    )


class PrivateWordsTest(unittest.TestCase):
    def setUp(self) -> None:
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        base = Path(folder.name)
        self.clone = base / "clone"
        self.server = base / "server.git"
        self.words = base / "words.txt"
        self.words.write_text(WORDS, encoding="utf-8")
        run("git", "init", "--quiet", "--bare", str(self.server), cwd=base)
        run("git", "init", "--quiet", "--initial-branch=main", str(self.clone), cwd=base)
        self.git("config", "user.name", "tester")
        self.git("config", "user.email", "tester@example.com")
        self.git("config", "commit.gpgsign", "false")
        self.git("config", "core.autocrlf", "false")
        self.git("config", "privatewords.file", str(self.words))
        self.git("remote", "add", "origin", str(self.server))
        # The real hook of this repository, with the real script.
        hook = self.clone / ".git" / "hooks" / "pre-push"
        script = (ROOT / "tools" / "private_words.py").as_posix()
        python = Path(sys.executable).as_posix()
        hook.write_text(f'#!/bin/sh\nexec "{python}" "{script}" push "$1"\n', encoding="utf-8")
        hook.chmod(0o755)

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

    def push(self, *refs: str) -> subprocess.CompletedProcess[str]:
        return run("git", "push", "origin", *(refs or ("main",)), cwd=self.clone)

    def assert_stopped(self, result: subprocess.CompletedProcess[str], text: str) -> None:
        self.assertNotEqual(result.returncode, 0, "The push was not stopped.")
        self.assertIn(text, result.stderr)
        self.assertEqual(run("git", "for-each-ref", cwd=self.server).stdout, "")

    def test_a_push_without_a_private_word_goes_through(self) -> None:
        self.commit("a.txt", "Sample photos of a sample place.\n")
        result = self.push()
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_a_word_in_a_file_stops_the_push(self) -> None:
        self.commit("a.txt", PRIVATE_LINE)
        self.assert_stopped(self.push(), "Hidden Harbour")

    def test_a_word_that_a_later_commit_removed_stops_the_push(self) -> None:
        self.commit("a.txt", PRIVATE_LINE)
        self.commit("a.txt", "Nothing.\n")
        self.assert_stopped(self.push(), "a.txt")

    def test_a_word_in_a_file_that_a_later_commit_deleted_stops_the_push(self) -> None:
        self.commit("a.txt", PRIVATE_LINE)
        self.git("rm", "--quiet", "a.txt")
        self.git("commit", "--quiet", "-m", "docs: remove a file")
        self.assert_stopped(self.push(), "a.txt")

    def test_a_word_in_a_file_name_stops_the_push(self) -> None:
        self.commit("photos/hidden_harbour/a.txt", "Nothing.\n")
        self.assert_stopped(self.push(), "file name")

    def test_a_new_name_for_an_old_file_stops_the_push(self) -> None:
        self.commit("a.txt", "Nothing.\n")
        self.assertEqual(self.push().returncode, 0)
        self.git("mv", "a.txt", "HiddenHarbour.txt")
        self.git("commit", "--quiet", "-m", "docs: rename a file")
        result = self.push()
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("file name", result.stderr)

    def test_a_word_in_a_commit_message_stops_the_push(self) -> None:
        self.commit("a.txt", "Nothing.\n", "docs: add the text of HIDDEN HARBOUR")
        self.assert_stopped(self.push(), "commit message or author")

    def test_a_word_in_the_author_name_stops_the_push(self) -> None:
        self.git("config", "user.name", "Hidden Harbour")
        self.commit("a.txt", "Nothing.\n")
        self.assert_stopped(self.push(), "commit message or author")

    def test_a_word_in_a_branch_name_or_a_tag_message_stops_the_push(self) -> None:
        self.commit("a.txt", "Nothing.\n")
        self.git("branch", "hidden-harbour")
        self.assert_stopped(self.push("hidden-harbour"), "name of the branch or tag")
        self.git("tag", "-a", "v1", "-m", "For Hidden Harbour")
        self.assert_stopped(self.push("v1"), "tag message")

    def test_other_ways_to_write_a_word_stop_the_push(self) -> None:
        texts = {
            "capital letters": "BJØRNØY",
            "two lines": "the Hidden\n    Harbour",
            "a JSON text": '{"place": "Bj\\u00f8rn\\u00f8y"}',
            "a web address": "https://example.com/Bj%C3%B8rn%C3%B8y",
            "an HTML text": "Bj&oslash;rn&oslash;y",
            "an old Windows file": "Bjørnøy".encode("cp1252"),
            "a UTF-16 file": "Bjørnøy".encode("utf-16"),
            "the data of a photo": b"\xff\xd8\xff\x00\x01Hidden Harbour\x00\xfe",
        }
        for number, (name, text) in enumerate(texts.items()):
            with self.subTest(name):
                self.git("switch", "--quiet", "--orphan", f"test-{number}")
                self.commit("a.txt", text)
                self.assert_stopped(self.push(f"test-{number}"), "a.txt")

    def test_a_word_in_a_merge_commit_stops_the_push(self) -> None:
        self.commit("a.txt", "Nothing.\n")
        self.git("switch", "--quiet", "-c", "side")
        self.commit("b.txt", "Nothing.\n")
        self.git("switch", "--quiet", "main")
        self.git("merge", "--quiet", "--no-ff", "--no-commit", "side")
        self.commit("c.txt", PRIVATE_LINE, "chore: merge side")
        self.assert_stopped(self.push(), "c.txt")

    def test_a_push_stops_without_a_word_list(self) -> None:
        self.commit("a.txt", "Nothing.\n")
        self.words.unlink()
        self.assert_stopped(self.push(), "no private word list")
        self.git("config", "--unset", "privatewords.file")
        self.assert_stopped(self.push(), "no private word list")

    def test_a_push_stops_with_an_empty_word_list(self) -> None:
        self.commit("a.txt", "Nothing.\n")
        self.words.write_text("# Only a comment.\n\n", encoding="utf-8")
        self.assert_stopped(self.push(), "no private word list")

    def test_a_branch_can_be_deleted(self) -> None:
        self.commit("a.txt", "Nothing.\n")
        self.assertEqual(self.push("main", "main:other").returncode, 0)
        result = self.push(":other")
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_a_text_for_a_web_page_is_checked(self) -> None:
        script = str(ROOT / "tools" / "private_words.py")
        text = self.clone / "text.md"
        text.write_text(PRIVATE_LINE, encoding="utf-8")
        result = run(sys.executable, script, "text", str(text), cwd=self.clone)
        self.assertEqual(result.returncode, 1)
        text.write_text("Nothing.\n", encoding="utf-8")
        result = run(sys.executable, script, "text", str(text), cwd=self.clone)
        self.assertEqual(result.returncode, 0, result.stderr)


if __name__ == "__main__":
    unittest.main()
