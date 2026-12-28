"""Stops a push that would make a private word public.

The history of a public repository is public too. Thus this check reads each new commit, and not
only the last state: the author, the message, the file names and the full content of each changed
file. The word list is on the computer of the developer and never in the repository:

    git config privatewords.file /path/to/the/list.txt

The list has one word or group of words on each line. A line that starts with "#" is a comment.

    private_words.py push <remote>    reads the lines that git gives to a pre-push hook
    private_words.py text <file>...   checks texts for a web page, for example of a pull request
"""

import html
import re
import subprocess
import sys
import unicodedata
import urllib.parse
from collections.abc import Iterator
from pathlib import Path


class CheckError(Exception):
    """The check cannot run, so the push must stop."""


def git(*arguments: str, data: bytes | None = None) -> bytes:
    result = subprocess.run(["git", *arguments], input=data, capture_output=True)
    if result.returncode != 0:
        raise CheckError(f"git {arguments[0]}: {result.stderr.decode(errors='replace').strip()}")
    return result.stdout


def folded(text: str) -> str:
    return unicodedata.normalize("NFKC", text).casefold()


def read_words() -> dict[str, re.Pattern[str]]:
    setting = subprocess.run(["git", "config", "--path", "privatewords.file"], capture_output=True)
    path = Path(setting.stdout.decode().strip())
    lines = path.read_text(encoding="utf-8-sig").splitlines() if path.is_file() else []
    words = [line.strip() for line in lines if line.strip() and not line.startswith("#")]
    if not words:
        raise CheckError(
            "There is no private word list, or it is empty. Set its path with"
            " 'git config privatewords.file <path>'."
        )
    # Between two words of a group, a text can have a line end, and a name can have "_" or nothing.
    return {
        word: re.compile(r"[\s_.\-]*".join(re.escape(part) for part in folded(word).split()))
        for word in words
    }


def readings(data: bytes) -> Iterator[str]:
    """Gives the texts that a person or a program can read in the data."""
    text = data.decode("utf-8", errors="replace")
    yield text
    # Old Windows files. Without the zeros, also UTF-16 and texts in binary files.
    yield data.replace(b"\0", b"").decode("latin-1")
    yield html.unescape(text)
    yield urllib.parse.unquote(text)
    yield re.sub(r"\\u([0-9a-fA-F]{4})", lambda match: chr(int(match[1], 16)), text)


def find(words: dict[str, re.Pattern[str]], data: bytes) -> list[str]:
    texts = {folded(text) for text in readings(data)}
    return [word for word, pattern in words.items() if any(map(pattern.search, texts))]


def read_objects(names: list[str]) -> Iterator[bytes]:
    output = git("cat-file", "--batch", data="".join(f"{name}\n" for name in names).encode())
    position = 0
    for name in names:
        end = output.index(b"\n", position)
        header = output[position:end].split()
        if len(header) != 3:
            raise CheckError(f"git cannot read {name}.")
        start = end + 1
        position = start + int(header[2]) + 1
        yield output[start : position - 1]


def changed_files(commit: str) -> Iterator[tuple[str, str]]:
    """Gives the content id and the path of each file that the commit adds or changes."""
    output = git(
        *("diff-tree", "-r", "-m", "--root", "--no-commit-id", "--no-renames", "--raw", "-z"),
        *("--diff-filter=d", commit),
    )
    fields = output.decode("utf-8", errors="replace").split("\0")
    for change, path in zip(fields[::2], fields[1::2], strict=False):
        _, mode, _, content, _ = change.split(" ")
        # A submodule has a commit of a different repository in place of a content.
        yield ("" if mode == "160000" else content), path


def check_commits(words: dict[str, re.Pattern[str]], commits: list[str]) -> Iterator[str]:
    places: dict[str, str] = {}
    for commit, data in zip(commits, read_objects(commits), strict=True):
        for word in find(words, data):
            yield f"{commit[:10]}, commit message or author: {word}"
        for content, path in changed_files(commit):
            for word in find(words, path.encode()):
                yield f"{commit[:10]}, file name {path}: {word}"
            if content:
                places.setdefault(content, f"{commit[:10]}, {path}")
    for place, data in zip(places.values(), read_objects(list(places)), strict=True):
        for word in find(words, data):
            yield f"{place}: {word}"


def check_push(words: dict[str, re.Pattern[str]], remote: str, lines: list[str]) -> Iterator[str]:
    new = []
    for line in lines:
        _, local, remote_name, _ = line.split(" ")
        # A deleted branch has an id of zeros.
        if not local.strip("0"):
            continue
        new.append(local)
        for word in find(words, remote_name.encode()):
            yield f"name of the branch or tag {remote_name}: {word}"
        if git("cat-file", "-t", local).strip() == b"tag":
            for word in find(words, next(read_objects([local]))):
                yield f"tag message of {remote_name}: {word}"
    if new:
        commits = git("rev-list", *new, "--not", f"--remotes={remote}").decode().split()
        yield from check_commits(words, commits)
        print(f"Private words: checked {len(commits)} new commits.", file=sys.stderr)


def main(arguments: list[str]) -> int:
    match arguments:
        case ["push", remote, *_]:
            words = read_words()
            found = list(check_push(words, remote, sys.stdin.read().splitlines()))
        case ["text", *files] if files:
            words = read_words()
            found = [
                f"{file}: {word}" for file in files for word in find(words, Path(file).read_bytes())
            ]
        case _:
            print(__doc__, file=sys.stderr)
            return 2
    for line in found:
        print(f"Private word in {line}", file=sys.stderr)
    return 1 if found else 0


if __name__ == "__main__":
    sys.stderr.reconfigure(encoding="utf-8")
    try:
        sys.exit(main(sys.argv[1:]))
    except CheckError as error:
        sys.exit(f"The check for private words cannot run. {error}")
