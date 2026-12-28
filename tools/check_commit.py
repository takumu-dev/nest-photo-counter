"""Runs all checks on one commit, in a clean copy.

A file that is not in the commit thus cannot hide a failure.

    check_commit.py [commit]             runs the checks, and remembers a pass
    check_commit.py [commit] --report    also shows the result on GitHub as "Local checks"
"""

import argparse
import os
import shutil
import stat
import subprocess
import sys
import tempfile
from pathlib import Path

CHECK = ["tools/check.py"]
# Git sets variables for its hooks. They would point all commands to the wrong repository.
ENVIRONMENT = {name: value for name, value in os.environ.items() if not name.startswith("GIT_")}


def git(*arguments: str, cwd: Path | None = None) -> str:
    result = subprocess.run(
        ["git", *arguments], cwd=cwd, env=ENVIRONMENT, capture_output=True, encoding="utf-8"
    )
    if result.returncode != 0:
        raise SystemExit(f"git {arguments[0]}: {result.stderr.strip()}")
    return result.stdout.strip()


def delete(folder: Path) -> None:
    def make_writable(function, path, _) -> None:
        # Git makes its files read-only, and Windows does not delete such a file.
        os.chmod(path, stat.S_IWRITE)
        function(path)

    shutil.rmtree(folder, onexc=make_writable)


def passes(commit: str, repository: Path) -> bool:
    copy = Path(tempfile.mkdtemp(prefix="nest-photo-counter-check-"))
    try:
        git("clone", "--quiet", "--no-checkout", str(repository), str(copy))
        git("checkout", "--quiet", "--detach", commit, cwd=copy)
        return subprocess.run([sys.executable, *CHECK], cwd=copy, env=ENVIRONMENT).returncode == 0
    finally:
        delete(copy)


def report(commit: str, passed: bool) -> None:
    text = "Format, analysis, tests and packages passed" if passed else "A check failed"
    program = shutil.which("gh")
    if program is None:
        raise SystemExit("The report needs the GitHub program gh.")
    subprocess.run(
        [
            *(program, "api", "--silent", f"repos/{{owner}}/{{repo}}/statuses/{commit}"),
            *("-f", "context=Local checks", "-f", f"description={text}"),
            *("-f", f"state={'success' if passed else 'failure'}"),
        ],
        check=True,
    )


def main(arguments: list[str]) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("commit", nargs="?", default="HEAD")
    parser.add_argument("--report", action="store_true")
    options = parser.parse_args(arguments)

    commit = git("rev-parse", "--verify", f"{options.commit}^{{commit}}")
    memory = Path(git("rev-parse", "--path-format=absolute", "--git-common-dir")) / "passed-checks"
    known = memory.read_text().split() if memory.exists() else []
    passed = commit in known
    if passed:
        print(f"All checks passed before for {commit}.")
    else:
        passed = passes(commit, Path(git("rev-parse", "--show-toplevel")))
        if passed:
            with memory.open("a") as file:
                file.write(f"{commit}\n")
    if options.report:
        report(commit, passed)
    return 0 if passed else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
